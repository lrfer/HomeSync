using FluentValidation;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Hubs;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using MongoDB.Driver;
using Microsoft.AspNetCore.Authorization;

namespace HomeSync.Api.Controllers;

public class PantryController : BaseApiController
{
    private readonly IPantryService _pantryService;
    private readonly IHubContext<SyncHub> _hubContext;
    private readonly IRepository<User> _userRepository;
    private readonly IIAService _iaService;
    private readonly IUserContext _userContext;

    public PantryController(
        IPantryService pantryService,
        IHubContext<SyncHub> hubContext,
        IRepository<User> userRepository,
        IIAService iaService,
        IUserContext userContext)
    {
        _pantryService = pantryService;
        _hubContext = hubContext;
        _userRepository = userRepository;
        _iaService = iaService;
        _userContext = userContext;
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
        var items = await _pantryService.GetAllAsync();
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
        var item = await _pantryService.GetByIdAsync(id);
        return OkMapOrNotFound<PantryItemDto>(item, $"Item de despensa com ID '{id}' não foi encontrado.");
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
        var items = await _pantryService.GetExpiringAsync(days);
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
        var created = await _pantryService.CreateAsync(item);
        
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
        var existing = await _pantryService.GetByIdAsync(id);
        if (existing is null)
        {
            throw new Exceptions.NotFoundException($"Item de despensa com ID '{id}' não foi encontrado para atualização.");
        }

        var item = Mapper.Map<PantryItem>(itemDto);
        item.Id = id;
        await _pantryService.UpdateAsync(id, item);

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
        var existing = await _pantryService.GetByIdAsync(id);
        if (existing is null)
        {
            throw new Exceptions.NotFoundException($"Item de despensa com ID '{id}' não foi encontrado para dedução.");
        }
        await _pantryService.DeductQuantityAsync(id, quantity);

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
        var existing = await _pantryService.GetByIdAsync(id);
        if (existing is null)
        {
            throw new Exceptions.NotFoundException($"Item de despensa com ID '{id}' não foi encontrado para exclusão.");
        }
        await _pantryService.DeleteAsync(id);

        await BroadcastChangeAsync();

        return NoContent();
    }

    /// <summary>
    /// Processa a imagem de uma tabela nutricional utilizando OCR e IA para extrair dados do ingrediente.
    /// </summary>
    /// <param name="file">O arquivo de imagem da tabela nutricional.</param>
    /// <response code="200">Processamento concluído com sucesso.</response>
    /// <response code="400">Nenhum arquivo enviado ou inválido.</response>
    /// <response code="401">Usuário não autenticado.</response>
    [HttpPost("parse-product-ocr")]
    [ProducesResponseType(typeof(PantryOcrResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ParseProductOcr(IFormFile file)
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

        var result = await _iaService.ParseProductOcrAsync(base64Image);

        return Ok(new { success = true, data = result });
    }
}
