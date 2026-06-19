using HomeSync.Api.Services;
using HomeSync.Api.Architecture.CQRS;
using Microsoft.AspNetCore.Mvc;

namespace HomeSync.Api.Controllers;

/// <summary>
/// Configuração de 2FA (TOTP) do SystemAdmin. Rotas mantidas sob <c>api/v1/auth</c>
/// para preservar compatibilidade com os clientes existentes.
/// </summary>
[Route("api/v1/auth")]
public class TwoFactorController : BaseApiController
{
    private readonly IMediatorBus _mediator;
    private readonly IUserContext _userContext;

    public TwoFactorController(IMediatorBus mediator, IUserContext userContext)
    {
        _mediator = mediator;
        _userContext = userContext;
    }

    /// <summary>
    /// Inicia a configuração de 2FA para o SystemAdmin autenticado.
    /// Retorna o segredo Base32 e a URI otpauth:// para gerar o QR code.
    /// Chamar <c>POST /auth/confirm-2fa</c> com um código válido para ativar.
    /// </summary>
    /// <response code="200">Segredo gerado, aguardando confirmação.</response>
    /// <response code="403">Apenas SystemAdmin pode configurar 2FA.</response>
    [HttpPost("setup-2fa")]
    [ProducesResponseType(typeof(DTOs.Responses.TwoFactorSetupDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<DTOs.Responses.TwoFactorSetupDto>> SetupTwoFactor()
    {
        var userId = _userContext.GetRequiredUserId();

        var requester = await _mediator.QueryAsync(new Features.Auth.GetUserByIdQuery(userId));
        if (requester?.Role != Models.Roles.SystemAdmin)
            throw new Exceptions.ForbiddenException("Apenas SystemAdmin pode configurar 2FA.");

        var setup = await _mediator.SendAsync(new Features.Auth.SetupTwoFactorCommand(userId));
        return Ok(setup);
    }

    /// <summary>
    /// Confirma o código TOTP e ativa o 2FA para o SystemAdmin autenticado.
    /// </summary>
    /// <param name="request">Código TOTP gerado pelo authenticator para o segredo recém-criado.</param>
    /// <response code="200">2FA ativado com sucesso.</response>
    /// <response code="400">Código TOTP inválido ou sessão de setup expirada (chamar setup-2fa novamente).</response>
    /// <response code="403">Apenas SystemAdmin pode ativar 2FA.</response>
    [HttpPost("confirm-2fa")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ConfirmTwoFactor([FromBody] DTOs.Requests.ConfirmTwoFactorRequest request)
    {
        var userId = _userContext.GetRequiredUserId();

        var requester = await _mediator.QueryAsync(new Features.Auth.GetUserByIdQuery(userId));
        if (requester?.Role != Models.Roles.SystemAdmin)
            throw new Exceptions.ForbiddenException("Apenas SystemAdmin pode ativar 2FA.");

        var success = await _mediator.SendAsync(new Features.Auth.ConfirmTwoFactorCommand(userId, request.TotpCode));
        if (!success)
            return BadRequest(new { message = "Código TOTP inválido ou sessão de configuração expirada. Inicie o processo novamente em /auth/setup-2fa." });

        return Ok(new { message = "2FA ativado com sucesso. Guarde o segredo em local seguro." });
    }

    /// <summary>
    /// Desativa o 2FA do SystemAdmin autenticado.
    /// </summary>
    /// <response code="200">2FA desativado com sucesso.</response>
    /// <response code="403">Apenas SystemAdmin pode desativar 2FA.</response>
    [HttpDelete("disable-2fa")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> DisableTwoFactor()
    {
        var userId = _userContext.GetRequiredUserId();

        var requester = await _mediator.QueryAsync(new Features.Auth.GetUserByIdQuery(userId));
        if (requester?.Role != Models.Roles.SystemAdmin)
            throw new Exceptions.ForbiddenException("Apenas SystemAdmin pode desativar 2FA.");

        await _mediator.SendAsync(new Features.Auth.DisableTwoFactorCommand(userId));
        return Ok(new { message = "2FA desativado. Recomendamos ativar novamente assim que possível." });
    }
}
