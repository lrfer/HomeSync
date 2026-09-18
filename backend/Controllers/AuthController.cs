using HomeSync.Api.Models;
using HomeSync.Api.Services;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Features.Auth;
using HomeSync.Api.Features.Auth.Commands;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace HomeSync.Api.Controllers;

/// <summary>
/// Núcleo de autenticação: login (incl. 2ª etapa TOTP), cadastro, login com Google,
/// rotação de refresh token e logout. 2FA, senha, família e usuários estão em
/// controllers dedicados (todos sob o mesmo prefixo <c>api/v1/auth</c>).
/// </summary>
public class AuthController : BaseApiController
{
    private readonly IMediatorBus _mediator;
    private readonly IDistributedCache _distributedCache;
    private readonly ITokenService _tokenService;
    private readonly Features.Auth.Services.ILoginAttemptTracker _loginAttempts;

    public AuthController(
        IMediatorBus mediator,
        IDistributedCache distributedCache,
        ITokenService tokenService,
        Features.Auth.Services.ILoginAttemptTracker loginAttempts)
    {
        _mediator = mediator;
        _distributedCache = distributedCache;
        _tokenService = tokenService;
        _loginAttempts = loginAttempts;
    }

    /// <summary>
    /// IP do cliente para o lockout por (conta, IP). Já vem resolvido pelo UseForwardedHeaders
    /// quando a requisição passa por um proxy confiável.
    /// </summary>
    private string? ClientIp => HttpContext?.Connection.RemoteIpAddress?.ToString();

    /// <summary>
    /// Realiza a autenticação do usuário com base no e-mail e senha.
    /// Para SystemAdmin com 2FA ativado retorna <c>RequiresTotp=true</c> e um <c>PendingToken</c>;
    /// nesse caso chamar <c>POST /auth/verify-totp</c> para obter o JWT.
    /// </summary>
    /// <param name="request">Credenciais de acesso do usuário.</param>
    /// <response code="200">Autenticação bem-sucedida ou pendente de TOTP.</response>
    /// <response code="400">E-mail ou senha não fornecidos.</response>
    /// <response code="401">E-mail ou senha incorretos.</response>
    [HttpPost("login")]
    [AllowAnonymous]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("LoginPolicy")]
    [ProducesResponseType(typeof(AuthResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthResponseDto>> Login([FromBody] LoginRequest request)
    {
        var cleanEmail = request.Email.ToLowerInvariant().Trim();
        var clientIp = ClientIp;

        // R22-S9 / R23-S3: trava por conta, em dois níveis (IP e conta global) — ver ILoginAttemptTracker.
        if (await _loginAttempts.IsLockedOutAsync(cleanEmail, clientIp))
        {
            return StatusCode(StatusCodes.Status429TooManyRequests, new { message = "error.tooManyLoginAttempts" });
        }

        var user = await _mediator.SendAsync(new AuthenticateUserCommand(cleanEmail, request.Password));

        if (user == null)
        {
            await _loginAttempts.RegisterFailureAsync(cleanEmail, clientIp);
            return Unauthorized(new { message = "error.invalidCredentials" });
        }

        // SystemAdmin com 2FA ativado: emitir pending token e solicitar TOTP
        if (user.Role == Models.Roles.SystemAdmin && !string.IsNullOrEmpty(user.TwoFactorSecret))
        {
            // R23-S2: NÃO zera o contador aqui. Senha certa é só metade da autenticação; zerar
            // agora deixava quem já tem a senha repetir login → 10 chutes de código → login,
            // sem nunca acumular falha. O contador só zera no verify-totp bem-sucedido.
            var pendingToken = Guid.NewGuid().ToString("N");
            await _distributedCache.SetStringAsync(CacheKeys.GetTotpPendingKey(pendingToken), user.Id!,
                new DistributedCacheEntryOptions().SetAbsoluteExpiration(TimeSpan.FromMinutes(5)));
            return Ok(new AuthResponseDto { RequiresTotp = true, PendingToken = pendingToken });
        }

        await _loginAttempts.ResetAsync(cleanEmail, clientIp);

        var token = _tokenService.GenerateToken(user);
        var refreshToken = await _mediator.SendAsync(new IssueRefreshTokenCommand(user.Id!));
        var userDto = Mapper.Map<UserDto>(user);
        return Ok(new AuthResponseDto { User = userDto, Token = token, RefreshToken = refreshToken });
    }

    /// <summary>
    /// Segunda etapa do login para SystemAdmin com 2FA: valida o código TOTP e emite o JWT.
    /// </summary>
    /// <param name="request">Pending token (de <c>Login</c>) e código TOTP de 6 dígitos.</param>
    /// <response code="200">Autenticação completa, retorna JWT e refresh token.</response>
    /// <response code="401">Pending token expirado ou código TOTP inválido.</response>
    [HttpPost("verify-totp")]
    [AllowAnonymous]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("LoginPolicy")]
    [ProducesResponseType(typeof(AuthResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthResponseDto>> VerifyTotp([FromBody] DTOs.Requests.VerifyTotpRequest request)
    {
        var user = await _mediator.SendAsync(new Features.Auth.VerifyTotpCommand(request.PendingToken, request.TotpCode, ClientIp));
        if (user == null)
            return Unauthorized(new { message = "error.invalidTotpCodeOrSessionExpired" });

        var token = _tokenService.GenerateToken(user);
        var refreshToken = await _mediator.SendAsync(new IssueRefreshTokenCommand(user.Id!));
        var userDto = Mapper.Map<UserDto>(user);
        return Ok(new AuthResponseDto { User = userDto, Token = token, RefreshToken = refreshToken });
    }

    /// <summary>
    /// Cria uma nova conta de usuário no sistema.
    /// </summary>
    /// <param name="request">Dados para cadastro do novo usuário.</param>
    /// <response code="200">Cadastro realizado com sucesso, retorna token de acesso JWT.</response>
    /// <response code="400">E-mail, senha ou código de família inválidos.</response>
    /// <response code="491">Erro de concorrência ou conflito de e-mail.</response>
    [HttpPost("register")]
    [AllowAnonymous]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("RegisterPolicy")]
    [ProducesResponseType(typeof(AuthResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AuthResponseDto>> Register([FromBody] RegisterRequest request)
    {
        var cleanEmail = request.Email.ToLowerInvariant().Trim();
        var existingUser = await _mediator.QueryAsync(new GetUserByEmailQuery(cleanEmail));
        if (existingUser != null)
        {
            throw new Exceptions.ConflictException("error.emailAlreadyRegistered");
        }

        var user = await _mediator.SendAsync(new CreateUserCommand(cleanEmail, request.Name ?? "", request.Password, request.FamilyCode));

        var token = _tokenService.GenerateToken(user);
        var refreshToken = await _mediator.SendAsync(new IssueRefreshTokenCommand(user.Id!));
        var userDto = Mapper.Map<UserDto>(user);
        return Ok(new AuthResponseDto { User = userDto, Token = token, RefreshToken = refreshToken });
    }

    /// <summary>
    /// Login com Google: valida o ID token no servidor e reencontra, vincula ou cria o usuário.
    /// </summary>
    /// <param name="request">ID token emitido pelo Google para o cliente (web ou Android).</param>
    /// <response code="200">Autenticação completa, retorna JWT e refresh token.</response>
    /// <response code="401">Token inválido, expirado, de outro app, ou e-mail não verificado.</response>
    /// <response code="409">O e-mail já está vinculado a outra conta Google.</response>
    /// <response code="503">Login com Google não configurado (<c>GoogleAuth:ClientIds</c> vazio).</response>
    [HttpPost("google-login")]
    [AllowAnonymous]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("LoginPolicy")]
    [ProducesResponseType(typeof(AuthResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<AuthResponseDto>> GoogleLogin([FromBody] GoogleLoginRequest request)
    {
        // Antes era um atalho de dev que chamava o login de senha com o e-mail que o cliente
        // mandasse — o IdToken nunca era conferido. Agora o token é a ÚNICA fonte de identidade.
        var user = await _mediator.SendAsync(new GoogleSignInCommand(request.IdToken));

        var token = _tokenService.GenerateToken(user);
        var refreshToken = await _mediator.SendAsync(new IssueRefreshTokenCommand(user.Id!));
        var userDto = Mapper.Map<UserDto>(user);
        return Ok(new AuthResponseDto { User = userDto, Token = token, RefreshToken = refreshToken });
    }

    /// <summary>
    /// Renova o access token usando um refresh token válido. Implementa rotação: o token antigo é revogado e um novo par é emitido.
    /// </summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("TokenPolicy")]
    [ProducesResponseType(typeof(AuthResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<AuthResponseDto>> RefreshToken([FromBody] DTOs.Requests.RefreshTokenRequest request)
    {
        var result = await _mediator.SendAsync(new RotateRefreshTokenCommand(request.RefreshToken));
        var newAccessToken = _tokenService.GenerateToken(result.User);
        return Ok(new AuthResponseDto
        {
            User = Mapper.Map<UserDto>(result.User),
            Token = newAccessToken,
            RefreshToken = result.NewRefreshToken
        });
    }

    /// <summary>
    /// Encerra a sessão revogando o refresh token fornecido.
    /// </summary>
    [HttpPost("logout")]
    [AllowAnonymous]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("TokenPolicy")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Logout([FromBody] DTOs.Requests.RefreshTokenRequest request)
    {
        await _mediator.SendAsync(new RevokeRefreshTokenCommand(request.RefreshToken));
        return Ok(new { message = "success.sessionEnded" });
    }
}
