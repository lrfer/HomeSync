using HomeSync.Api.Services;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Features.Auth.Commands;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace HomeSync.Api.Controllers;

/// <summary>
/// Recuperação e alteração de senha. Rotas mantidas sob <c>api/v1/auth</c>.
/// </summary>
[Route("api/v1/auth")]
public class PasswordController : BaseApiController
{
    private readonly IMediatorBus _mediator;
    private readonly IUserContext _userContext;

    public PasswordController(IMediatorBus mediator, IUserContext userContext)
    {
        _mediator = mediator;
        _userContext = userContext;
    }

    /// <summary>
    /// Envia um link ou instruções de redefinição de senha para o e-mail informado.
    /// </summary>
    /// <param name="request">Dados de recuperação contendo o e-mail.</param>
    /// <response code="200">Instruções enviadas com sucesso.</response>
    /// <response code="400">E-mail inválido ou não informado.</response>
    [HttpPost("forgot-password")]
    [AllowAnonymous]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("LoginPolicy")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Email))
            return BadRequest(new { message = "E-mail é obrigatório." });

        await _mediator.SendAsync(new ForgotPasswordCommand(request.Email));

        // Sempre retorna 200 para não revelar se o e-mail existe
        return Ok(new { message = "Se o e-mail estiver cadastrado, as instruções de redefinição foram enviadas." });
    }

    /// <summary>
    /// Redefine a senha usando o token recebido por e-mail.
    /// </summary>
    /// <param name="request">Token de redefinição e nova senha.</param>
    /// <response code="200">Senha redefinida com sucesso.</response>
    /// <response code="400">Token inválido, expirado ou senha ausente.</response>
    [HttpPost("reset-password")]
    [AllowAnonymous]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("LoginPolicy")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Token) || string.IsNullOrWhiteSpace(request.NewPassword))
            return BadRequest(new { message = "Token e nova senha são obrigatórios." });

        var success = await _mediator.SendAsync(new ResetPasswordCommand(request.Token, request.NewPassword));

        if (!success)
            return BadRequest(new { message = "Token inválido ou expirado." });

        return Ok(new { message = "Senha redefinida com sucesso. Faça login com a nova senha." });
    }

    /// <summary>
    /// Altera a senha do usuário autenticado.
    /// </summary>
    /// <param name="request">Senhas atual e nova.</param>
    /// <response code="200">Senha alterada com sucesso.</response>
    /// <response code="400">Identificação ausente ou senha atual incorreta.</response>
    /// <response code="404">Usuário não encontrado.</response>
    [HttpPut("change-password")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
    {
        var requestingUserId = _userContext.GetRequiredUserId("Identificação do solicitante é necessária.");

        await _mediator.SendAsync(new ChangePasswordCommand(requestingUserId, request));

        return Ok(new { success = true, message = "Senha alterada com sucesso." });
    }
}
