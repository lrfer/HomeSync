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
/// Núcleo de autenticação: login (incl. 2ª etapa TOTP), cadastro, SSO simulado,
/// rotação de refresh token e logout. 2FA, senha, família e usuários estão em
/// controllers dedicados (todos sob o mesmo prefixo <c>api/v1/auth</c>).
/// </summary>
public class AuthController : BaseApiController
{
    private readonly IMediatorBus _mediator;
    private readonly IDistributedCache _distributedCache;
    private readonly ITokenService _tokenService;
    private readonly IWebHostEnvironment _env;
    private readonly IConfiguration _configuration;

    public AuthController(
        IMediatorBus mediator,
        IDistributedCache distributedCache,
        ITokenService tokenService,
        IWebHostEnvironment env,
        IConfiguration configuration)
    {
        _mediator = mediator;
        _distributedCache = distributedCache;
        _tokenService = tokenService;
        _env = env;
        _configuration = configuration;
    }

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
        var user = await _mediator.SendAsync(new AuthenticateUserCommand(cleanEmail, request.Password));

        if (user == null)
        {
            return Unauthorized(new { message = "error.invalidCredentials" });
        }

        // SystemAdmin com 2FA ativado: emitir pending token e solicitar TOTP
        if (user.Role == Models.Roles.SystemAdmin && !string.IsNullOrEmpty(user.TwoFactorSecret))
        {
            var pendingToken = Guid.NewGuid().ToString("N");
            await _distributedCache.SetStringAsync(CacheKeys.GetTotpPendingKey(pendingToken), user.Id!,
                new DistributedCacheEntryOptions().SetAbsoluteExpiration(TimeSpan.FromMinutes(5)));
            return Ok(new AuthResponseDto { RequiresTotp = true, PendingToken = pendingToken });
        }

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
        var user = await _mediator.SendAsync(new Features.Auth.VerifyTotpCommand(request.PendingToken, request.TotpCode));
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
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("LoginPolicy")]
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
    /// Efetua um login rápido ou cria a conta automaticamente caso não exista (uso simplificado).
    /// </summary>
    /// <param name="request">Dados do login rápido.</param>
    /// <response code="200">Login ou cadastro rápido realizado com sucesso.</response>
    /// <response code="400">Parâmetros inválidos.</response>
    [HttpPost("login-basic")]
    [AllowAnonymous]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("LoginPolicy")]
    [ProducesResponseType(typeof(AuthResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AuthResponseDto>> LoginBasic([FromBody] LoginBasicRequest request)
    {
        var cleanEmail = request.Email.ToLowerInvariant().Trim();
        var password = request.Password ?? "";

        var existingUser = await _mediator.QueryAsync(new GetUserByEmailQuery(cleanEmail));
        if (existingUser != null || string.IsNullOrEmpty(request.Name))
        {
            var user = await _mediator.SendAsync(new AuthenticateUserCommand(cleanEmail, password));
            if (user == null)
            {
                // Se um nome foi fornecido, a intenção era criar conta, mas o e-mail já existia.
                // Para não confirmar a existência do e-mail, usamos uma mensagem genérica unificada.
                return Unauthorized(new { message = "error.invalidCredentials" });
            }

            if (user.Role == Models.Roles.SystemAdmin && !string.IsNullOrEmpty(user.TwoFactorSecret))
            {
                var pendingToken = Guid.NewGuid().ToString("N");
                await _distributedCache.SetStringAsync(CacheKeys.GetTotpPendingKey(pendingToken), user.Id!,
                    new DistributedCacheEntryOptions().SetAbsoluteExpiration(TimeSpan.FromMinutes(5)));
                return Ok(new AuthResponseDto { RequiresTotp = true, PendingToken = pendingToken });
            }

            var token = _tokenService.GenerateToken(user);
            var refreshToken = await _mediator.SendAsync(new IssueRefreshTokenCommand(user.Id!));
            return Ok(new AuthResponseDto { User = Mapper.Map<UserDto>(user), Token = token, RefreshToken = refreshToken });
        }
        else
        {
            var newUser = await _mediator.SendAsync(new CreateUserCommand(cleanEmail, request.Name ?? "", password, request.FamilyCode));

            var token = _tokenService.GenerateToken(newUser);
            var refreshToken = await _mediator.SendAsync(new IssueRefreshTokenCommand(newUser.Id!));
            return Ok(new AuthResponseDto { User = Mapper.Map<UserDto>(newUser), Token = token, RefreshToken = refreshToken });
        }
    }

    /// <summary>
    /// Realiza a autenticação utilizando credenciais do Google Sign-In (SSO).
    /// </summary>
    /// <param name="request">Token ID e dados opcionais do Google.</param>
    /// <response code="200">Autenticação com Google bem-sucedida.</response>
    /// <response code="400">Falha ou desativado em produção.</response>
    [HttpPost("google-login")]
    [AllowAnonymous]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("LoginPolicy")]
    [ProducesResponseType(typeof(AuthResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AuthResponseDto>> GoogleLogin([FromBody] GoogleLoginRequest request)
    {
        if (!_env.IsDevelopment())
        {
            throw new Exceptions.BadRequestException("error.googleSsoDisabledInProduction");
        }

        return await Login(new LoginRequest { Email = request.Email ?? "sso-temp@homesync.com", Password = "" });
    }

    /// <summary>
    /// Renova o access token usando um refresh token válido. Implementa rotação: o token antigo é revogado e um novo par é emitido.
    /// </summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("LoginPolicy")]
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
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("LoginPolicy")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Logout([FromBody] DTOs.Requests.RefreshTokenRequest request)
    {
        await _mediator.SendAsync(new RevokeRefreshTokenCommand(request.RefreshToken));
        return Ok(new { message = "success.sessionEnded" });
    }
}
