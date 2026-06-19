using HomeSync.Api.Models;
using HomeSync.Api.Services;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Features.Auth;
using HomeSync.Api.Features.Auth.Commands;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace HomeSync.Api.Controllers;

/// <summary>
/// Consulta e gestão de usuários/conta. Rotas mantidas sob <c>api/v1/auth</c>.
/// </summary>
[Route("api/v1/auth")]
public class UsersController : BaseApiController
{
    private readonly IMediatorBus _mediator;
    private readonly IMemoryCache _memoryCache;
    private readonly IUserContext _userContext;

    public UsersController(IMediatorBus mediator, IMemoryCache memoryCache, IUserContext userContext)
    {
        _mediator = mediator;
        _memoryCache = memoryCache;
        _userContext = userContext;
    }

    /// <summary>
    /// Retorna os dados resumidos de um usuário específico pelo ID.
    /// </summary>
    /// <param name="id">ID do usuário.</param>
    /// <response code="200">Usuário retornado com sucesso.</response>
    /// <response code="404">Usuário não encontrado.</response>
    [HttpGet("user/{id}")]
    [ProducesResponseType(typeof(UserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserDto>> GetUser(string id)
    {
        var requestingUserId = _userContext.UserId;
        var requester = requestingUserId != null ? await _mediator.QueryAsync(new GetUserByIdQuery(requestingUserId)) : null;

        bool isSelf = id == requestingUserId;
        bool isSystemAdmin = requester?.Role == Roles.SystemAdmin;
        bool isFamilyAdminOfTarget = false;

        if (!isSelf && !isSystemAdmin && requester?.Role == Roles.FamilyAdmin)
        {
            var target = await _mediator.QueryAsync(new GetUserByIdQuery(id));
            isFamilyAdminOfTarget = target?.FamilyId == requester.FamilyId && !string.IsNullOrEmpty(requester.FamilyId);
        }

        if (!isSelf && !isSystemAdmin && !isFamilyAdminOfTarget)
        {
            throw new Exceptions.ForbiddenException("Acesso negado: você só pode consultar o seu próprio perfil ou de membros da sua família (admin).");
        }

        var user = await _mediator.QueryAsync(new GetUserByIdQuery(id));
        return OkMapOrNotFound<UserDto>(user, "Usuário não encontrado.");
    }

    /// <summary>
    /// Retorna uma lista global de todos os usuários cadastrados (Apenas SystemAdmin).
    /// Autorização via JWT (apenas SystemAdmin).
    /// </summary>
    /// <response code="200">Lista de usuários retornada com sucesso.</response>
    /// <response code="403">Permissão insuficiente (não é SystemAdmin).</response>
    [HttpGet("users")]
    [ProducesResponseType(typeof(List<UserDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<List<UserDto>>> GetAllUsers()
    {
        var requestingUserId = _userContext.UserId;
        var requester = requestingUserId != null ? await _mediator.QueryAsync(new GetUserByIdQuery(requestingUserId)) : null;
        if (requester == null || requester.Role != Roles.SystemAdmin)
        {
            throw new Exceptions.ForbiddenException("Apenas Administradores do Sistema têm acesso global.");
        }

        var users = await _mediator.QueryAsync(new GetAllUsersQuery());
        return OkMap<List<UserDto>>(users);
    }

    /// <summary>
    /// Exclui um usuário do sistema (Apenas SystemAdmin).
    /// Autorização via JWT (apenas SystemAdmin).
    /// </summary>
    /// <param name="id">ID do usuário a ser excluído.</param>
    /// <response code="204">Usuário excluído com sucesso.</response>
    /// <response code="403">Permissão insuficiente.</response>
    /// <response code="404">Usuário alvo não encontrado.</response>
    [HttpDelete("users/{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteUser(string id)
    {
        var requestingUserId = _userContext.UserId;
        var requester = requestingUserId != null ? await _mediator.QueryAsync(new GetUserByIdQuery(requestingUserId)) : null;
        if (requester == null || requester.Role != Roles.SystemAdmin)
        {
            throw new Exceptions.ForbiddenException("Apenas Administradores do Sistema podem excluir usuários.");
        }

        var user = await _mediator.QueryAsync(new GetUserByIdQuery(id));
        if (user == null)
        {
            throw new Exceptions.NotFoundException("error.userNotFound");
        }

        // Tratar transferência de admin caso o usuário a ser deletado seja FamilyAdmin
        if (!string.IsNullOrEmpty(user.FamilyId) && user.Role == Roles.FamilyAdmin)
        {
            await _mediator.SendAsync(new HandleFamilyAdminTransferCommand(id, user.FamilyId));
        }

        await _mediator.SendAsync(new DeleteUserCommand(id));
        _memoryCache.Remove(CacheKeys.GetUserPermissionsKey(id));

        return NoContent();
    }

    /// <summary>
    /// Exclui permanentemente a conta do usuário logado e todos os seus dados associados.
    /// Requer confirmação via senha atual para evitar exclusões causadas por sessões comprometidas.
    /// </summary>
    /// <param name="request">Senha atual do usuário como confirmação de identidade.</param>
    /// <response code="204">Conta e dados excluídos com sucesso.</response>
    /// <response code="400">Identificação ausente ou senha de confirmação incorreta.</response>
    /// <response code="401">Usuário não autenticado.</response>
    /// <response code="404">Usuário não encontrado no banco de dados.</response>
    [HttpDelete("delete-account")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteAccount([FromBody] DeleteAccountRequest request)
    {
        var userId = _userContext.GetRequiredUserId();

        var user = await _mediator.QueryAsync(new GetUserByIdQuery(userId));
        if (user == null)
        {
            throw new Exceptions.NotFoundException("Usuário não encontrado.");
        }

        // Confirmar identidade via senha antes de executar operação destrutiva irreversível.
        // Isso protege contra exclusões causadas por tokens JWT roubados ou sessões comprometidas.
        if (string.IsNullOrWhiteSpace(request.Password) ||
            string.IsNullOrEmpty(user.PasswordHash) ||
            !Helpers.PasswordHasher.VerifyPassword(request.Password, user.PasswordHash))
        {
            throw new Exceptions.BadRequestException("Senha de confirmação incorreta. Informe sua senha atual para prosseguir com a exclusão.");
        }

        await _mediator.SendAsync(new DeleteUserAccountCommand(userId));

        return NoContent();
    }

    /// <summary>
    /// Exporta todos os dados do usuário (receitas, despensa, diário e compras) em formato JSON.
    /// </summary>
    /// <response code="200">Exportação concluída. Retorna o pacote de dados do usuário.</response>
    /// <response code="401">Usuário não autenticado.</response>
    /// <response code="404">Usuário não encontrado.</response>
    [HttpGet("export-data")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ExportData()
    {
        var userId = _userContext.GetRequiredUserId();

        var exportPackage = await _mediator.QueryAsync(new ExportUserDataQuery(userId));
        return Ok(exportPackage);
    }
}
