using HomeSync.Api.Models;
using HomeSync.Api.Services;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Features.Auth;
using HomeSync.Api.Features.Auth.Commands;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace HomeSync.Api.Controllers;

/// <summary>
/// Grupos familiares: criação, ingresso, membros e permissões.
/// Rotas mantidas sob <c>api/v1/auth</c> para preservar compatibilidade.
/// </summary>
[Route("api/v1/auth")]
public class FamilyController : BaseApiController
{
    private readonly IMediatorBus _mediator;
    private readonly IMemoryCache _memoryCache;
    private readonly IUserContext _userContext;

    public FamilyController(IMediatorBus mediator, IMemoryCache memoryCache, IUserContext userContext)
    {
        _mediator = mediator;
        _memoryCache = memoryCache;
        _userContext = userContext;
    }

    /// <summary>
    /// Cria um novo grupo familiar associando o criador como administrador inicial.
    /// </summary>
    /// <param name="request">Nome da família e ID do criador.</param>
    /// <response code="200">Família criada com sucesso.</response>
    /// <response code="400">Parâmetros inválidos.</response>
    [HttpPost("create-family")]
    [ProducesResponseType(typeof(FamilyDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<FamilyDto>> CreateFamily([FromBody] CreateFamilyRequest request)
    {
        var creatorUserId = _userContext.GetRequiredUserId();

        var family = await _mediator.SendAsync(new CreateFamilyCommand(request.Name, creatorUserId));
        var creator = await _mediator.QueryAsync(new GetUserByIdQuery(creatorUserId));
        if (creator != null)
        {
            var cacheEntryOptions = new MemoryCacheEntryOptions()
                .SetAbsoluteExpiration(TimeSpan.FromMinutes(30));
            _memoryCache.Set(CacheKeys.GetUserPermissionsKey(creatorUserId), (creator.Role, creator.AllowedTabs), cacheEntryOptions);
        }
        return OkMap<FamilyDto>(family);
    }

    /// <summary>
    /// Associa um usuário a uma família existente através de um código exclusivo de convite.
    /// </summary>
    /// <param name="request">Código da família e ID do usuário.</param>
    /// <response code="200">Usuário associado à família com sucesso.</response>
    /// <response code="400">Código inválido ou erro de associação.</response>
    [HttpPost("join-family")]
    [ProducesResponseType(typeof(UserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<UserDto>> JoinFamily([FromBody] JoinFamilyRequest request)
    {
        var userId = _userContext.GetRequiredUserId();

        var success = await _mediator.SendAsync(new JoinFamilyCommand(userId, request.FamilyCode));
        if (!success)
        {
            throw new Exceptions.BadRequestException("Código de família inválido ou usuário não encontrado.");
        }

        var user = await _mediator.QueryAsync(new GetUserByIdQuery(userId));
        if (user != null)
        {
            var cacheEntryOptions = new MemoryCacheEntryOptions()
                .SetAbsoluteExpiration(TimeSpan.FromMinutes(30));
            _memoryCache.Set(CacheKeys.GetUserPermissionsKey(userId), (user.Role, user.AllowedTabs), cacheEntryOptions);
        }

        return OkMapOrNotFound<UserDto>(user, "Usuário não encontrado.");
    }

    /// <summary>
    /// Retorna todos os membros pertencentes a uma família específica.
    /// </summary>
    /// <param name="familyId">ID do grupo familiar.</param>
    /// <response code="200">Lista de membros retornada com sucesso.</response>
    [HttpGet("family-members/{familyId}")]
    [ProducesResponseType(typeof(List<UserDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<List<UserDto>>> GetFamilyMembers(string familyId)
    {
        var requestingUserId = _userContext.UserId;
        var requester = requestingUserId != null ? await _mediator.QueryAsync(new GetUserByIdQuery(requestingUserId)) : null;

        // Verifica tanto o claim do JWT quanto o FamilyId atual do banco (JWT pode estar defasado após create/join)
        bool isOwnFamily = _userContext.FamilyId == familyId || requester?.FamilyId == familyId;
        bool isSystemAdmin = requester?.Role == Roles.SystemAdmin;

        if (!isOwnFamily && !isSystemAdmin)
        {
            throw new Exceptions.ForbiddenException("Acesso negado: você só pode consultar membros da sua própria família.");
        }

        var members = await _mediator.QueryAsync(new GetFamilyMembersQuery(familyId));
        return OkMap<List<UserDto>>(members);
    }

    /// <summary>
    /// Atualiza as funções e permissões de acesso de um membro do grupo familiar.
    /// </summary>
    /// <param name="id">ID do usuário membro a ser editado.</param>
    /// <param name="request">Novas permissões e cargo do membro.</param>
    /// <response code="204">Permissões atualizadas com sucesso.</response>
    /// <response code="400">Identificação do solicitante ausente ou inválida.</response>
    /// <response code="403">Permissão insuficiente para alterar cargos.</response>
    /// <response code="404">Usuário solicitante ou membro alvo não encontrado.</response>
    [HttpPut("update-member-role/{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateMemberRole(string id, [FromBody] UpdateMemberRequest request)
    {
        await _mediator.SendAsync(new UpdateMemberRoleCommand(_userContext.UserId!, id, request));
        return NoContent();
    }

    /// <summary>
    /// Retorna os detalhes de um grupo familiar específico pelo ID.
    /// </summary>
    /// <param name="familyId">ID da família.</param>
    /// <response code="200">Família retornada com sucesso.</response>
    /// <response code="404">Família não encontrada.</response>
    [HttpGet("family/{familyId}")]
    [ProducesResponseType(typeof(FamilyDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FamilyDto>> GetFamily(string familyId)
    {
        var requestingUserId = _userContext.UserId;
        var requester = requestingUserId != null ? await _mediator.QueryAsync(new GetUserByIdQuery(requestingUserId)) : null;

        // Verifica tanto o claim do JWT quanto o FamilyId atual do banco (JWT pode estar defasado após create/join)
        bool isOwnFamily = _userContext.FamilyId == familyId || requester?.FamilyId == familyId;
        bool isSystemAdmin = requester?.Role == Roles.SystemAdmin;

        if (!isOwnFamily && !isSystemAdmin)
        {
            throw new Exceptions.ForbiddenException("Acesso negado: você só pode consultar os dados da sua própria família.");
        }

        var family = await _mediator.QueryAsync(new GetFamilyByIdQuery(familyId));
        return OkMapOrNotFound<FamilyDto>(family, "Família não encontrada.");
    }

    /// <summary>
    /// Retorna uma lista global de todas as famílias cadastradas (Apenas SystemAdmin).
    /// Autorização via JWT (apenas SystemAdmin).
    /// </summary>
    /// <response code="200">Lista de famílias retornada com sucesso.</response>
    /// <response code="403">Permissão insuficiente (não é SystemAdmin).</response>
    [HttpGet("families")]
    [ProducesResponseType(typeof(List<FamilyDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<List<FamilyDto>>> GetAllFamilies()
    {
        var requestingUserId = _userContext.UserId;
        var requester = requestingUserId != null ? await _mediator.QueryAsync(new GetUserByIdQuery(requestingUserId)) : null;
        if (requester == null || requester.Role != Roles.SystemAdmin)
        {
            throw new Exceptions.ForbiddenException("Apenas Administradores do Sistema têm acesso global.");
        }

        var families = await _mediator.QueryAsync(new GetAllFamiliesQuery());
        return OkMap<List<FamilyDto>>(families);
    }

    /// <summary>
    /// Remove um usuário da sua família atual.
    /// Autorização via JWT (SystemAdmin ou FamilyAdmin com permissão de remoção).
    /// </summary>
    /// <param name="id">ID do usuário a ser removido.</param>
    /// <response code="204">Usuário removido da família com sucesso.</response>
    /// <response code="403">Permissão insuficiente.</response>
    /// <response code="404">Usuário solicitante ou alvo não encontrado.</response>
    [HttpPut("remove-from-family/{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveFromFamily(string id)
    {
        var requestingUserId = _userContext.GetRequiredUserId("Identificação do solicitante é necessária.");

        await _mediator.SendAsync(new RemoveFromFamilyCommand(requestingUserId, id));

        return NoContent();
    }

    /// <summary>
    /// Desassocia o usuário logado da sua família atual, redefinindo-o para membro independente.
    /// </summary>
    /// <response code="200">Saída da família concluída com sucesso. Retorna os dados do usuário atualizados.</response>
    /// <response code="401">Usuário não autenticado.</response>
    /// <response code="404">Usuário não encontrado.</response>
    [HttpPut("leave-family")]
    [ProducesResponseType(typeof(UserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserDto>> LeaveFamily()
    {
        var userId = _userContext.GetRequiredUserId();

        var user = await _mediator.QueryAsync(new GetUserByIdQuery(userId));
        if (user == null)
        {
            throw new Exceptions.NotFoundException("Usuário não encontrado.");
        }

        // Se o usuário é FamilyAdmin, transferir o cargo antes de sair
        if (!string.IsNullOrEmpty(user.FamilyId) && user.Role == Roles.FamilyAdmin)
        {
            await _mediator.SendAsync(new HandleFamilyAdminTransferCommand(userId, user.FamilyId));
        }

        user.FamilyId = null;
        user.Role = Roles.Member;
        user.AllowedTabs = new List<string> { AllowedTabs.Recipes, AllowedTabs.Shopping, AllowedTabs.Pantry, AllowedTabs.Diet, AllowedTabs.Dashboard };

        await _mediator.SendAsync(new UpdateUserCommand(userId, user));
        _memoryCache.Remove(CacheKeys.GetUserPermissionsKey(userId));

        return OkMap<UserDto>(user);
    }
}
