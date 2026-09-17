using FluentValidation;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Hubs;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Features.Shopping;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using System;
using System.Text;
using System.IO;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Linq;
using Microsoft.AspNetCore.Authorization;

namespace HomeSync.Api.Controllers;

[Authorize(Policy = "RequiresShopping")]
public class ShoppingController : BaseApiController
{
    private const long MaxOcrFileSize = Models.ApiLimits.MaxOcrFileSize;
    private readonly IMediatorBus _mediator;
    private readonly IHubContext<SyncHub> _hubContext;
    private readonly IAiAssistantService _iaService;
    private readonly IUserContext _userContext;
    private readonly IOcrSanitizerService _ocrSanitizerService;

    public ShoppingController(
        IMediatorBus mediator,
        IHubContext<SyncHub> hubContext,
        IAiAssistantService iaService,
        IUserContext userContext,
        IOcrSanitizerService ocrSanitizerService)
    {
        _mediator = mediator;
        _hubContext = hubContext;
        _iaService = iaService;
        _userContext = userContext;
        _ocrSanitizerService = ocrSanitizerService;
    }

    /// <summary>
    /// Avisa o grupo do perfil. O argumento é novo: sem ele o cliente não conseguia distinguir
    /// "item finalizado por outro comprador" (fantasma, D8) de "item que sumiu".
    /// </summary>
    private async Task BroadcastChangeAsync(string action = "updated", string? itemId = null, string? scopeTagId = null)
    {
        var groupName = _userContext.ActiveProfileId;
        if (string.IsNullOrEmpty(groupName)) return;

        await _hubContext.Clients.Group(groupName).SendAsync("ShoppingUpdated", new ShoppingChangeNotification
        {
            Action = action,
            ItemId = itemId,
            ScopeTagId = scopeTagId,
            UserId = _userContext.UserId,
            UserName = _userContext.UserName ?? _userContext.UserEmail,
        });
    }

    /// <summary>
    /// Retorna todos os itens da lista de compras da família.
    /// </summary>
    /// <response code="200">Lista de itens retornada com sucesso.</response>
    /// <response code="401">Usuário não autenticado.</response>
    [HttpGet]
    [ProducesResponseType(typeof(List<ShoppingItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<List<ShoppingItemDto>>> GetAll()
    {
        var items = await _mediator.QueryAsync(new GetShoppingItemsQuery());
        return OkMap<List<ShoppingItemDto>>(items);
    }

    /// <summary>
    /// Cria e adiciona um novo item à lista de compras.
    /// </summary>
    /// <param name="itemDto">Dados do novo item.</param>
    /// <response code="201">Item criado com sucesso.</response>
    /// <response code="400">Dados inválidos fornecidos.</response>
    /// <response code="401">Usuário não autenticado.</response>
    [HttpPost]
    [ProducesResponseType(typeof(ShoppingItemDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ShoppingItemDto>> Create(ShoppingItemDto itemDto)
    {
        var item = Mapper.Map<ShoppingItem>(itemDto);
        var created = await _mediator.SendAsync(new CreateShoppingItemCommand(item, itemDto.TagPath));

        await BroadcastChangeAsync("created", created.Id);

        return CreatedAtAction(nameof(GetAll), new { }, Mapper.Map<ShoppingItemDto>(created));
    }

    /// <summary>
    /// Adiciona múltiplos itens de uma vez à lista de compras.
    /// </summary>
    /// <param name="itemDtos">Lista de novos itens.</param>
    /// <response code="204">Itens adicionados com sucesso.</response>
    /// <response code="400">Nenhum item fornecido ou dados inválidos.</response>
    /// <response code="401">Usuário não autenticado.</response>
    [HttpPost("batch")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> CreateBatch(List<ShoppingItemDto> itemDtos)
    {
        if (itemDtos == null || itemDtos.Count == 0)
        {
            throw new Exceptions.BadRequestException("error.noItemSent");
        }

        var items = Mapper.Map<List<ShoppingItem>>(itemDtos);
        await _mediator.SendAsync(new CreateShoppingItemsBatchCommand(items, itemDtos[0].TagPath));

        await BroadcastChangeAsync("created");

        return NoContent();
    }

    /// <summary>
    /// Retorna o preço sugerido do item (último preço pago).
    /// </summary>
    /// <param name="name">Nome do produto.</param>
    /// <response code="200">Preço sugerido retornado.</response>
    /// <response code="204">Sem histórico de preço para o produto.</response>
    /// <response code="400">Nome do produto não informado.</response>
    /// <response code="401">Usuário não autenticado.</response>
    [HttpGet("suggested-price")]
    [ProducesResponseType(typeof(decimal), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<decimal?>> GetSuggestedPrice([FromQuery] string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            throw new Exceptions.BadRequestException("error.productNameRequired");
        }

        var price = await _mediator.QueryAsync(new GetLastShoppingItemPriceQuery(name));
        // R19-C5: 0 era sentinela ambígua (item grátis vs. sem histórico) — sem preço → 204.
        if (price == null) return NoContent();
        return Ok(price);
    }

    /// <summary>
    /// Retorna os gastos com compras no intervalo, a partir dos registros de compra.
    /// Inclui a parcela gasta com itens FORA da lista.
    /// </summary>
    [HttpGet("expenses")]
    [ProducesResponseType(typeof(ExpensesResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ExpensesResponseDto>> GetExpenses([FromQuery] DateTime from, [FromQuery] DateTime to)
    {
        var result = await _mediator.QueryAsync(new GetShoppingExpensesQuery(from, to));
        return Ok(new ExpensesResponseDto
        {
            TotalSpent = result.TotalSpent,
            UnplannedSpent = result.UnplannedSpent,
            Records = Mapper.Map<List<PurchaseRecordDto>>(result.Records)
        });
    }

    /// <summary>
    /// Compras concluídas no intervalo (aba Compras). Um mesmo dia pode ter vários registros —
    /// duas pessoas, dois mercados, duas notas.
    /// </summary>
    [HttpGet("purchases")]
    [ProducesResponseType(typeof(List<PurchaseRecordDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<List<PurchaseRecordDto>>> GetPurchases([FromQuery] DateTime from, [FromQuery] DateTime to)
    {
        var records = await _mediator.QueryAsync(new GetPurchaseRecordsQuery(from, to));
        return OkMap<List<PurchaseRecordDto>>(records);
    }

    /// <summary>
    /// Registra uma compra que NÃO passou pela lista (nota fiscal lida por OCR ou lançamento
    /// manual): abastece a despensa e grava o registro de compra na mesma transação. Os itens
    /// entram como "fora da lista" na aba Gastos.
    /// </summary>
    /// <param name="request">Escopo, data e linhas da compra.</param>
    /// <response code="201">Compra registrada e despensa abastecida.</response>
    /// <response code="400">Nenhum item ou dados inválidos.</response>
    /// <response code="401">Usuário não autenticado.</response>
    [HttpPost("purchases")]
    [ProducesResponseType(typeof(PurchaseRecordDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<PurchaseRecordDto>> RecordPurchase(RecordPurchaseRequest request)
    {
        var lines = request.Items
            .Select(i => new RecordPurchaseLine(i.Name, i.Quantity, i.Unit, i.Price, i.PantryType))
            .ToList();

        var record = await _mediator.SendAsync(new RecordPurchaseCommand(request.ScopeTagId, request.PurchasedAt, lines, request.Source));

        await BroadcastChangeAsync("finished", scopeTagId: request.ScopeTagId);
        await BroadcastPantryChangeAsync();

        return CreatedAtAction(nameof(GetPurchases), new { }, Mapper.Map<PurchaseRecordDto>(record));
    }

    /// <summary>
    /// Substitui as linhas de uma compra registrada pelo resultado da conciliação com a nota
    /// fiscal. Lista vazia apaga o registro. O total é recalculado no servidor.
    /// </summary>
    /// <param name="id">ID do registro de compra.</param>
    /// <param name="request">Linhas finais.</param>
    /// <response code="204">Compra atualizada.</response>
    /// <response code="401">Usuário não autenticado.</response>
    /// <response code="404">Registro não encontrado.</response>
    [HttpPut("purchases/{id}/items")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ReplacePurchaseItems(string id, ReplacePurchaseRecordItemsRequest request)
    {
        var items = request.Items.Select(i => new PurchaseRecordItem
        {
            Name = i.Name,
            Quantity = i.Quantity,
            Unit = i.Unit,
            Price = i.Price,
            WasPlanned = i.WasPlanned ?? true,
            SourceShoppingItemId = i.SourceShoppingItemId,
        }).ToList();

        await _mediator.SendAsync(new ReplacePurchaseRecordItemsCommand(id, items));
        return NoContent();
    }

    private async Task BroadcastPantryChangeAsync()
    {
        var groupName = _userContext.ActiveProfileId;
        if (string.IsNullOrEmpty(groupName)) return;
        await _hubContext.Clients.Group(groupName).SendAsync("PantryUpdated");
    }

    /// <summary>
    /// Atualiza um item existente na lista de compras (ex: marcar como comprado/isChecked).
    /// </summary>
    /// <param name="id">ID do item de compras.</param>
    /// <param name="itemDto">Novos dados do item.</param>
    /// <response code="204">Item atualizado com sucesso.</response>
    /// <response code="400">Dados inválidos ou IDs divergentes.</response>
    /// <response code="401">Usuário não autenticado.</response>
    /// <response code="404">Item não encontrado.</response>
    [HttpPut("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(string id, ShoppingItemDto itemDto)
    {
        var existing = await _mediator.QueryAsync(new GetShoppingItemByIdQuery(id));
        if (existing == null)
        {
            throw new Exceptions.NotFoundException("error.shoppingItemNotFound");
        }

        var item = Mapper.Map<ShoppingItem>(itemDto);
        item.Id = id;
        await _mediator.SendAsync(new UpdateShoppingItemCommand(id, item, itemDto.TagPath));

        await BroadcastChangeAsync("updated", id);

        return NoContent();
    }

    /// <summary>
    /// Marca ou desmarca um item como comprado, sem tocar nos demais campos. É o que o modo
    /// compras usa a cada toque: o PUT completo sobrescrevia preço/categoria editados por outro
    /// comprador com a cópia local (last-write-wins do item inteiro).
    /// </summary>
    /// <param name="id">ID do item de compras.</param>
    /// <param name="request">Novo estado de marcação.</param>
    /// <response code="204">Marcação atualizada.</response>
    /// <response code="401">Usuário não autenticado.</response>
    /// <response code="404">Item não encontrado.</response>
    [HttpPatch("{id}/check")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetChecked(string id, SetCheckedRequest request)
    {
        await _mediator.SendAsync(new SetShoppingItemCheckedCommand(id, request.IsChecked));

        await BroadcastChangeAsync("updated", id);

        return NoContent();
    }

    /// <summary>
    /// Remove um item da lista de compras.
    /// </summary>
    /// <param name="id">ID do item.</param>
    /// <response code="204">Item removido com sucesso.</response>
    /// <response code="401">Usuário não autenticado.</response>
    /// <response code="404">Item não encontrado.</response>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(string id)
    {
        var existing = await _mediator.QueryAsync(new GetShoppingItemByIdQuery(id));
        if (existing == null)
        {
            throw new Exceptions.NotFoundException("error.shoppingItemNotFound");
        }

        await _mediator.SendAsync(new DeleteShoppingItemCommand(id));

        await BroadcastChangeAsync("deleted", id);

        return NoContent();
    }

    /// <summary>
    /// Remove todos os itens marcados/comprados da lista de compras.
    /// </summary>
    /// <response code="204">Itens limpos com sucesso.</response>
    /// <response code="401">Usuário não autenticado.</response>
    [HttpDelete("completed")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ClearCompleted()
    {
        await _mediator.SendAsync(new ClearCompletedShoppingItemsCommand());
        await BroadcastChangeAsync("cleared");
        return NoContent();
    }

    /// <summary>
    /// Finaliza a compra: abastece a dispensa com os itens marcados e os remove da lista.
    /// Operação atômica — dispensa e lista são atualizadas na mesma transação.
    /// O que não foi marcado PERMANECE na lista, salvo pedido explícito (D7).
    /// </summary>
    /// <param name="request">Escopo (tag), IDs marcados e o que fazer com os não marcados.</param>
    /// <response code="204">Lista finalizada e dispensa abastecida com sucesso.</response>
    /// <response code="401">Usuário não autenticado.</response>
    [HttpPost("finish")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> FinishShoppingList(FinishShoppingListRequest request)
    {
        await _mediator.SendAsync(new FinishShoppingListCommand(request.ScopeTagId, request.CheckedIds, request.RemoveUnchecked));
        await BroadcastChangeAsync("finished", scopeTagId: request.ScopeTagId);
        return NoContent();
    }

    /// <summary>
    /// Retorna sugestões de nomes de produtos com base no histórico de compras e base de dados.
    /// </summary>
    /// <param name="q">Termo de busca.</param>
    [HttpGet("suggestions")]
    [ProducesResponseType(typeof(List<SuggestionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<List<SuggestionDto>>> GetSuggestions([FromQuery] string q)
    {
        var suggestions = await _mediator.QueryAsync(new GetShoppingSuggestionsQuery(q));
        return Ok(suggestions);
    }

    /// <summary>
    /// Retorna o total gasto por mês nos últimos N meses, ordenado cronologicamente.
    /// Inclui meses sem compras (totalSpent = 0) para completar a série do gráfico.
    /// </summary>
    /// <param name="months">Número de meses a incluir (padrão 6, máx 24).</param>
    /// <response code="200">Série mensal de gastos retornada com sucesso.</response>
    [HttpGet("expenses/monthly")]
    [ProducesResponseType(typeof(List<MonthlyExpenseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<List<MonthlyExpenseDto>>> GetMonthlyExpenses(
        [FromQuery] int months = 6)
    {
        var data = await _mediator.QueryAsync(new GetMonthlyExpensesQuery(months));
        return Ok(data);
    }

    /// <summary>
    /// Retorna sugestões proativas de recompra baseadas no histórico do perfil,
    /// ordenadas por frequência × recência (decaimento exponencial em 30 dias).
    /// Itens já presentes na lista ativa (não marcados) são excluídos.
    /// </summary>
    /// <param name="limit">Número máximo de sugestões retornadas (padrão 15, máx 50).</param>
    /// <response code="200">Lista de sugestões ordenadas por relevância.</response>
    [HttpGet("smart-suggestions")]
    [ProducesResponseType(typeof(List<SmartShoppingSuggestionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<List<SmartShoppingSuggestionDto>>> GetSmartSuggestions(
        [FromQuery] int limit = 15)
    {
        limit = Math.Clamp(limit, 1, 50);
        var suggestions = await _mediator.QueryAsync(new GetSmartShoppingSuggestionsQuery(limit));
        return Ok(suggestions);
    }

    /// <summary>
    /// Retorna os logs de auditoria de atividades familiares (últimos 50 registros).
    /// </summary>
    /// <param name="familyId">ID da família.</param>
    /// <response code="200">Lista de logs retornada com sucesso.</response>
    /// <response code="400">ID da família não informado.</response>
    /// <response code="401">Usuário não autenticado.</response>
    [HttpGet("family/logs")]
    [Filters.FamilyAccessFilter("error.onlyQueryOwnFamilyData")]
    [ProducesResponseType(typeof(List<FamilyAuditLog>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetFamilyLogs([FromQuery] string familyId)
    {
        if (string.IsNullOrEmpty(familyId))
        {
            throw new Exceptions.BadRequestException("error.familyIdRequired");
        }

        var logs = await _mediator.QueryAsync(new GetFamilyAuditLogsQuery(familyId));
        return Ok(logs); // a query já limita a 50 (R19-C5: Take duplicado removido)
    }

    /// <summary>
    /// Processa a imagem de um cupom fiscal (NFC-e) usando OCR e IA para extrair itens comprados e preços.
    /// </summary>
    /// <param name="file">Arquivo de imagem do cupom fiscal.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <response code="200">Cupom processado com sucesso. Retorna itens e valor total.</response>
    /// <response code="400">Nenhum arquivo enviado ou arquivo inválido.</response>
    /// <response code="401">Usuário não autenticado.</response>
    [HttpPost("parse-receipt-ocr")]
    [RequestSizeLimit(MaxOcrFileSize)]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("OcrPolicy")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ParseReceiptOcr(IFormFile file, CancellationToken cancellationToken)
    {
        if (file == null || file.Length == 0)
        {
            throw new Exceptions.BadRequestException("error.noImageFileSent");
        }

        byte[] fileBytes;
        using (var ms = new MemoryStream())
        {
            await file.CopyToAsync(ms, cancellationToken);
            fileBytes = ms.ToArray();
        }

        // R19-B3: valida a assinatura binária antes de encaminhar ao Gemini como imagem.
        if (!Helpers.ImageFileValidator.IsSupportedImage(fileBytes))
        {
            throw new Exceptions.BadRequestException("error.invalidImageFile");
        }

        string base64Image = Convert.ToBase64String(fileBytes);

        var parsedItems = await _iaService.ParseReceiptOcrAsync(base64Image, cancellationToken);
        var sanitizedItems = new List<DTOs.Responses.NfceItem>();
        double total = 0;

        var profileId = _userContext.GetRequiredActiveProfileId();

        foreach (var item in parsedItems)
        {
            var sanitized = await _ocrSanitizerService.SanitiseAsync(item.Name, item.Price, profileId);
            
            var sanitizedItem = new DTOs.Responses.NfceItem
            {
                Name = sanitized.Name,
                Quantity = sanitized.Quantity,
                Unit = sanitized.Unit,
                Price = sanitized.Price ?? 0,
                Tags = item.Tags,
                RequiresManualReview = sanitized.RequiresManualReview
            };
            
            sanitizedItems.Add(sanitizedItem);
            total += (double)sanitizedItem.Price * sanitizedItem.Quantity;
        }

        return Ok(new
        {
            success = true,
            total = total,
            items = sanitizedItems
        });
    }
}
