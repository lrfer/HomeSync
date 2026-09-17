using FluentValidation;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Hubs;
using HomeSync.Api.Models;
using HomeSync.Api.Models.Nutrition;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Features.Pantry;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using System.IO;
using System.Threading.Tasks;
using System.Collections.Generic;

namespace HomeSync.Api.Controllers;

[Authorize(Policy = "RequiresPantry")]
public class PantryController : BaseApiController
{
    private readonly IMediatorBus _mediator;
    private readonly IHubContext<SyncHub> _hubContext;
    private readonly IRepository<User> _userRepository;
    private readonly IAiAssistantService _iaService;
    private readonly IUserContext _userContext;
    private readonly IMacronutrientEngine _macronutrientEngine;

    public PantryController(
        IMediatorBus mediator,
        IHubContext<SyncHub> hubContext,
        IRepository<User> userRepository,
        IAiAssistantService iaService,
        IUserContext userContext,
        IMacronutrientEngine macronutrientEngine)
    {
        _mediator = mediator;
        _hubContext = hubContext;
        _userRepository = userRepository;
        _iaService = iaService;
        _userContext = userContext;
        _macronutrientEngine = macronutrientEngine;
    }

    private async Task BroadcastChangeAsync()
    {
        var groupName = _userContext.ActiveProfileId;
        if (!string.IsNullOrEmpty(groupName))
        {
            await _hubContext.Clients.Group(groupName).SendAsync("PantryUpdated");
        }
    }

    /// <summary>
    /// Retorna todos os itens disponíveis na despensa da família.
    /// </summary>
    /// <returns>Uma lista contendo os itens da despensa.</returns>
    /// <response code="200">Retorna a lista de itens com sucesso.</response>
    /// <response code="401">Usuário não autenticado.</response>
    [HttpGet]
    [ProducesResponseType(typeof(List<PantryItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<List<PantryItemDto>>> GetAll()
    {
        var items = await _mediator.QueryAsync(new GetPantryItemsQuery());
        return OkMap<List<PantryItemDto>>(items);
    }

    /// <summary>
    /// Retorna detalhes de um item de despensa específico pelo ID.
    /// </summary>
    /// <param name="id">O identificador único do item de despensa.</param>
    /// <returns>O item de despensa correspondente ao ID.</returns>
    /// <response code="200">Retorna o item de despensa solicitado.</response>
    /// <response code="401">Usuário não autenticado.</response>
    /// <response code="404">Se o item não for encontrado.</response>
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(PantryItemDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PantryItemDto>> GetById(string id)
    {
        var item = await _mediator.QueryAsync(new GetPantryItemByIdQuery(id));
        return OkMapOrNotFound<PantryItemDto>(item, "error.pantryItemNotFound");
    }

    /// <summary>
    /// Filtra itens da despensa próximos da data de vencimento.
    /// </summary>
    /// <param name="days">Número de dias limite para o vencimento (padrão: 3).</param>
    /// <response code="200">Retorna itens próximos da data de vencimento.</response>
    /// <response code="401">Usuário não autenticado.</response>
    [HttpGet("expiring")]
    [ProducesResponseType(typeof(List<PantryItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<List<PantryItemDto>>> GetExpiring([FromQuery] int days = 3)
    {
        var items = await _mediator.QueryAsync(new GetExpiringPantryItemsQuery(days));
        return OkMap<List<PantryItemDto>>(items);
    }

    /// <summary>
    /// Cria e adiciona um novo item à despensa.
    /// </summary>
    /// <param name="itemDto">Dados do item a ser criado.</param>
    /// <response code="201">Item criado com sucesso.</response>
    /// <response code="400">Dados inválidos enviados.</response>
    /// <response code="401">Usuário não autenticado.</response>
    [HttpPost]
    [ProducesResponseType(typeof(PantryItemDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<PantryItemDto>> Create(PantryItemDto itemDto)
    {
        var item = Mapper.Map<PantryItem>(itemDto);
        var created = await _mediator.SendAsync(new CreatePantryItemCommand(item));
        
        await BroadcastChangeAsync();

        return CreatedAtAction(nameof(GetById), new { id = created.Id }, Mapper.Map<PantryItemDto>(created));
    }

    /// <summary>
    /// Atualiza dados de um item de despensa existente.
    /// </summary>
    /// <param name="id">ID do item de despensa.</param>
    /// <param name="itemDto">Novos dados do item.</param>
    /// <response code="204">Item atualizado com sucesso.</response>
    /// <response code="400">Dados inválidos ou ID não coincidente.</response>
    /// <response code="401">Usuário não autenticado.</response>
    /// <response code="404">Item não encontrado no banco.</response>
    [HttpPut("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(string id, PantryItemDto itemDto)
    {
        var existing = await _mediator.QueryAsync(new GetPantryItemByIdQuery(id));
        if (existing is null)
        {
            throw new Exceptions.NotFoundException("error.pantryItemNotFound");
        }

        var item = Mapper.Map<PantryItem>(itemDto);
        item.Id = id;
        await _mediator.SendAsync(new UpdatePantryItemCommand(id, item));

        await BroadcastChangeAsync();

        return NoContent();
    }

    /// <summary>
    /// Deduz uma quantidade específica de um item da despensa.
    /// </summary>
    /// <param name="id">ID do item de despensa.</param>
    /// <param name="quantity">Quantidade a ser deduzida.</param>
    /// <response code="204">Quantidade deduzida com sucesso.</response>
    /// <response code="401">Usuário não autenticado.</response>
    /// <response code="404">Item não encontrado.</response>
    [HttpPatch("{id}/deduct")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Deduct(string id, [FromQuery] double quantity)
    {
        // R22-B1: query param sem validação. Negativo chegava em PantryItem.DeductQuantity, que
        // lança ArgumentException → o middleware global classificava como erro não tratado e
        // devolvia 500, gravando uma linha na tabela de logs a cada chamada. É entrada inválida
        // do cliente: 400, sem log.
        if (double.IsNaN(quantity) || double.IsInfinity(quantity) || quantity <= 0)
        {
            throw new Exceptions.BadRequestException("error.validation.quantityMustBePositive");
        }

        var existing = await _mediator.QueryAsync(new GetPantryItemByIdQuery(id));
        if (existing is null)
        {
            throw new Exceptions.NotFoundException("error.pantryItemNotFound");
        }
        await _mediator.SendAsync(new DeductPantryItemQuantityCommand(id, quantity));

        await BroadcastChangeAsync();

        return NoContent();
    }

    /// <summary>
    /// Remove um item de despensa por ID.
    /// </summary>
    /// <param name="id">ID do item de despensa a ser removido.</param>
    /// <response code="204">Item removido com sucesso.</response>
    /// <response code="401">Usuário não autenticado.</response>
    /// <response code="404">Item não encontrado.</response>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(string id)
    {
        var existing = await _mediator.QueryAsync(new GetPantryItemByIdQuery(id));
        if (existing is null)
        {
            throw new Exceptions.NotFoundException("error.pantryItemNotFound");
        }
        await _mediator.SendAsync(new DeletePantryItemCommand(id));

        await BroadcastChangeAsync();

        return NoContent();
    }

    /// <summary>
    /// Processa a imagem de uma tabela nutricional utilizando OCR e IA para extrair dados do ingrediente.
    /// </summary>
    /// <param name="file">O arquivo de imagem da tabela nutricional.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <response code="200">Processamento concluído com sucesso.</response>
    /// <response code="400">Nenhum arquivo enviado ou inválido.</response>
    /// <response code="401">Usuário não autenticado.</response>
    [HttpPost("parse-product-ocr")]
    [RequestSizeLimit(ApiLimits.MaxOcrFileSize)]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("OcrPolicy")]
    [ProducesResponseType(typeof(PantryOcrResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ParseProductOcr(IFormFile file, CancellationToken cancellationToken)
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
        var result = await _iaService.ParseProductOcrAsync(base64Image, cancellationToken);

        return Ok(new { success = true, data = result });
    }

    /// <summary>
    /// Consulta os macronutrientes de um produto buscando na hierarquia: Catálogo Local -> Catálogo Global -> Open Food Facts -> Fallback Genérico.
    /// </summary>
    /// <param name="barcode">O código de barras do produto (opcional).</param>
    /// <param name="name">O nome do produto (opcional).</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    [HttpGet("lookup-nutrition")]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("NutritionPolicy")]
    [ProducesResponseType(typeof(ProductNutritionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ProductNutritionDto>> LookupNutrition([FromQuery] string? barcode, [FromQuery] string? name, CancellationToken cancellationToken)
    {
        var result = await _macronutrientEngine.LookupNutritionAsync(barcode, name, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Envia e salva a tabela nutricional do produto via Crowdsourcing (Catálogo Global e Catálogo Local).
    /// </summary>
    /// <param name="request">Dados do produto e macros.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    [HttpPost("crowdsource")]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("NutritionPolicy")]
    [ProducesResponseType(typeof(CommercialProduct), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Crowdsource(CrowdsourceProductRequest request, CancellationToken cancellationToken)
    {
        var profileId = _userContext.GetRequiredActiveProfileId();
        if (string.IsNullOrEmpty(profileId))
        {
            throw new Exceptions.BadRequestException("error.activeProfileNotIdentified");
        }

        var macros = new Macros
        {
            Calories = request.Calories,
            Carbs = request.Carbs,
            Proteins = request.Proteins,
            Fats = request.Fats,
            Fiber = request.Fiber,
            Sodium = request.Sodium
        };

        var product = await _macronutrientEngine.CrowdsourceProductAsync(
            request.Barcode, request.Name, request.Brand, macros, profileId, cancellationToken);

        await BroadcastChangeAsync();

        return Ok(product);
    }
}
