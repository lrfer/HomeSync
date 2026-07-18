using System.Collections.Generic;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Features.Tags;
using HomeSync.Api.Hubs;
using HomeSync.Api.Models;
using HomeSync.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;

namespace HomeSync.Api.Controllers;

/// <summary>
/// Tags em 2 níveis. Em compras, a tag principal É a lista (D1) — antes essas listas viviam no
/// <c>localStorage</c> do navegador e por isso não eram compartilhadas com a família.
/// </summary>
public class TagsController : BaseApiController
{
    private readonly IMediatorBus _mediator;
    private readonly IHubContext<SyncHub> _hubContext;
    private readonly IUserContext _userContext;

    public TagsController(IMediatorBus mediator, IHubContext<SyncHub> hubContext, IUserContext userContext)
    {
        _mediator = mediator;
        _hubContext = hubContext;
        _userContext = userContext;
    }

    private async Task BroadcastChangeAsync()
    {
        var groupName = _userContext.ActiveProfileId;
        if (string.IsNullOrEmpty(groupName)) return;

        await _hubContext.Clients.Group(groupName).SendAsync("ShoppingUpdated", new ShoppingChangeNotification
        {
            Action = "tags",
            UserId = _userContext.UserId,
            UserName = _userContext.UserName ?? _userContext.UserEmail,
        });
    }

    /// <summary>
    /// Árvore de tags do perfil (principais com suas subtags) e o contador de itens ativos.
    /// </summary>
    /// <param name="scope">shopping (padrão), recipe ou pantry.</param>
    [HttpGet]
    [ProducesResponseType(typeof(List<TagDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<List<TagDto>>> GetTree([FromQuery] string scope = TagScopes.Shopping)
    {
        var tree = await _mediator.QueryAsync(new GetTagTreeQuery(scope));
        return Ok(tree);
    }

    /// <summary>
    /// Cria uma tag. Idempotente: se já existir (mesmo nome, mesmo pai, ignorando caixa), devolve a existente.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(TagDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<TagDto>> Create(CreateTagRequest request)
    {
        var tag = await _mediator.SendAsync(new CreateTagCommand(request.Name, request.ParentId, request.Scope));
        await BroadcastChangeAsync();

        return CreatedAtAction(nameof(GetTree), new { scope = tag.Scope }, Mapper.Map<TagDto>(tag));
    }

    /// <summary>Renomeia a tag (a unicidade por nível continua valendo).</summary>
    [HttpPut("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Rename(string id, RenameTagRequest request)
    {
        await _mediator.SendAsync(new RenameTagCommand(id, request.Name));
        await BroadcastChangeAsync();
        return NoContent();
    }

    /// <summary>
    /// Remove a tag e realoca os itens do ramo — subtag devolve para a principal, principal
    /// devolve para a "Geral". A "Geral" não pode ser removida.
    /// </summary>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(string id)
    {
        await _mediator.SendAsync(new DeleteTagCommand(id));
        await BroadcastChangeAsync();
        return NoContent();
    }
}
