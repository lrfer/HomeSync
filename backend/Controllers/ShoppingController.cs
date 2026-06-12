using FluentValidation;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Hubs;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using System.Text;
using System.Net.Http.Headers;
using MongoDB.Driver;
using Microsoft.AspNetCore.Authorization;

namespace HomeSync.Api.Controllers;

public class ShoppingController : BaseApiController
{
    private readonly IShoppingService _shoppingService;
    private readonly IHubContext<SyncHub> _hubContext;
    private readonly IRepository<FamilyAuditLog> _auditLogRepository;
    private readonly IIAService _iaService;
    private readonly IUserContext _userContext;
    private readonly IOcrSanitizerService _ocrSanitizerService;

    public ShoppingController(
        IShoppingService shoppingService,
        IHubContext<SyncHub> hubContext,
        IRepository<FamilyAuditLog> auditLogRepository,
        IIAService iaService,
        IUserContext userContext,
        IOcrSanitizerService ocrSanitizerService)
    {
        _shoppingService = shoppingService;
        _hubContext = hubContext;
        _auditLogRepository = auditLogRepository;
        _iaService = iaService;
        _userContext = userContext;
        _ocrSanitizerService = ocrSanitizerService;
    }

    private async Task BroadcastChangeAsync()
    {
        var groupName = _userContext.ActiveProfileId;
        if (!string.IsNullOrEmpty(groupName))
        {
            await _hubContext.Clients.Group(groupName).SendAsync("ShoppingUpdated");
        }
    }

    private async Task LogActivityAsync(string action)
    {
        try
        {
            var familyId = _userContext.FamilyId;
            var userId = _userContext.UserId;
            var userName = _userContext.UserName;
            var userEmail = _userContext.UserEmail;

            string famId = !string.IsNullOrEmpty(familyId) ? familyId : userId ?? string.Empty;
            if (!string.IsNullOrEmpty(famId) && !string.IsNullOrEmpty(userId))
            {
                await _auditLogRepository.CreateAsync(new FamilyAuditLog
                {
                    FamilyId = famId,
                    UserId = userId,
                    UserName = userName ?? userEmail ?? "Usuário",
                    Action = action,
                    CreatedAt = DateTime.UtcNow
                });
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Erro ao gravar log de auditoria familiar: {ex.Message}");
        }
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
        var items = await _shoppingService.GetAllAsync();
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
        var created = await _shoppingService.CreateAsync(item);

        await BroadcastChangeAsync();
        await LogActivityAsync($"adicionou o item '{created.Name}' ({created.Quantity} {created.Unit})");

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
            throw new Exceptions.BadRequestException("Nenhum item enviado.");
        }
        
        var items = Mapper.Map<List<ShoppingItem>>(itemDtos);
        await _shoppingService.CreateBatchAsync(items);

        await BroadcastChangeAsync();
        await LogActivityAsync($"adicionou {items.Count} itens via importação");

        return NoContent();
    }

    /// <summary>
    /// Atualiza os dados de um item da lista de compras.
    /// </summary>
    /// <param name="id">ID do item a ser atualizado.</param>
    /// <param name="itemDto">Novos dados do item.</param>
    /// <response code="204">Item atualizado com sucesso.</response>
    /// <response code="401">Usuário não autenticado.</response>
    /// <response code="404">Item não encontrado.</response>
    [HttpPut("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(string id, ShoppingItemDto itemDto)
    {
        var existing = await _shoppingService.GetByIdAsync(id);
        if (existing is null)
        {
            throw new Exceptions.NotFoundException($"Item de compras com ID '{id}' não foi encontrado para atualização.");
        }

        var item = Mapper.Map<ShoppingItem>(itemDto);
        item.Id = id;
        
        // Se mudou de não marcado para marcado, preenche CheckedAt
        if (item.IsChecked && !existing.IsChecked)
        {
            item.CheckedAt = DateTime.UtcNow;
            await LogActivityAsync($"marcou como comprado o item '{item.Name}'");
        }
        else if (!item.IsChecked && existing.IsChecked)
        {
            item.CheckedAt = null;
            await LogActivityAsync($"desmarcou o item '{item.Name}'");
        }
        else
        {
            await LogActivityAsync($"editou o item '{item.Name}'");
        }

        await _shoppingService.UpdateAsync(id, item);

        await BroadcastChangeAsync();

        return NoContent();
    }

    /// <summary>
    /// Remove um item da lista de compras por ID.
    /// </summary>
    /// <param name="id">ID do item a ser removido.</param>
    /// <response code="204">Item removido com sucesso.</response>
    /// <response code="401">Usuário não autenticado.</response>
    /// <response code="404">Item não encontrado.</response>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(string id)
    {
        var existing = await _shoppingService.GetByIdAsync(id);
        if (existing is null)
        {
            throw new Exceptions.NotFoundException($"Item de compras com ID '{id}' não foi encontrado para exclusão.");
        }

        await _shoppingService.DeleteAsync(id);

        await BroadcastChangeAsync();
        await LogActivityAsync($"excluiu o item '{existing.Name}'");

        return NoContent();
    }

    /// <summary>
    /// Retorna o último preço registrado para um item com o nome fornecido.
    /// </summary>
    /// <param name="name">Nome do item (ex: arroz, feijão).</param>
    /// <response code="200">Preço retornado com sucesso (pode ser null se não houver registros).</response>
    /// <response code="401">Usuário não autenticado.</response>
    [HttpGet("last-price")]
    [ProducesResponseType(typeof(double?), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<double?>> GetLastPrice([FromQuery] string name)
    {
        var price = await _shoppingService.GetLastPriceAsync(name);
        return Ok(price);
    }

    /// <summary>
    /// Retorna o total de despesas e os itens comprados em um intervalo de datas.
    /// </summary>
    /// <param name="from">Data inicial do filtro.</param>
    /// <param name="to">Data final do filtro.</param>
    /// <response code="200">Resultado das despesas retornado com sucesso.</response>
    /// <response code="401">Usuário não autenticado.</response>
    [HttpGet("expenses")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetExpenses([FromQuery] DateTime from, [FromQuery] DateTime to)
    {
        var result = await _shoppingService.GetExpensesAsync(from, to);
        return Ok(new
        {
            totalSpent = result.TotalSpent,
            items = Mapper.Map<List<ShoppingItemDto>>(result.Items)
        });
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
        await _shoppingService.ClearCompletedAsync();
        await BroadcastChangeAsync();
        await LogActivityAsync("limpou os itens marcados da lista de compras");
        return NoContent();
    }

    /// <summary>
    /// Retorna os logs de auditoria de atividades familiares (últimos 50 registros).
    /// </summary>
    /// <param name="familyId">ID da família.</param>
    /// <response code="200">Lista de logs retornada com sucesso.</response>
    /// <response code="400">ID da família não informado.</response>
    /// <response code="401">Usuário não autenticado.</response>
    [HttpGet("family-logs")]
    [ProducesResponseType(typeof(List<FamilyAuditLog>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetFamilyLogs([FromQuery] string familyId)
    {
        if (string.IsNullOrEmpty(familyId))
        {
            throw new Exceptions.BadRequestException("ID da família é obrigatório.");
        }

        var builder = Builders<FamilyAuditLog>.Filter;
        var filter = builder.Eq(l => l.FamilyId, familyId);
        
        var logs = await _auditLogRepository.FindAsync(filter);
        var sorted = logs.OrderByDescending(l => l.CreatedAt).Take(50).ToList();
        return Ok(sorted);
    }

    /// <summary>
    /// Processa a imagem de um cupom fiscal (NFC-e) usando OCR e IA para extrair itens comprados e preços.
    /// </summary>
    /// <param name="file">Arquivo de imagem do cupom fiscal.</param>
    /// <response code="200">Cupom processado com sucesso. Retorna itens e valor total.</response>
    /// <response code="400">Nenhum arquivo enviado ou arquivo inválido.</response>
    /// <response code="401">Usuário não autenticado.</response>
    [HttpPost("parse-receipt-ocr")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ParseReceiptOcr(IFormFile file)
    {
        if (file == null || file.Length == 0)
        {
            throw new Exceptions.BadRequestException("Nenhum arquivo de imagem enviado.");
        }

        byte[] fileBytes;
        using (var ms = new MemoryStream())
        {
            await file.CopyToAsync(ms);
            fileBytes = ms.ToArray();
        }
        string base64Image = Convert.ToBase64String(fileBytes);

        var parsedItems = await _iaService.ParseReceiptOcrAsync(base64Image);
        var sanitizedItems = new List<DTOs.Responses.NfceItem>();
        double total = 0;

        var profileId = _userContext.ActiveProfileId;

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
            total += sanitizedItem.Price * sanitizedItem.Quantity;
        }

        return Ok(new
        {
            success = true,
            total = total,
            items = sanitizedItems
        });
    }
}
