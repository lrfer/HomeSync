using HomeSync.Api.Models;
using HomeSync.Api.Services;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Repositories;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Features.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace HomeSync.Api.Controllers;

public class AuthController : BaseApiController
{
    private readonly IMediatorBus _mediator;
    private readonly IMemoryCache _memoryCache;
    private readonly ITokenService _tokenService;
    private readonly IWebHostEnvironment _env;
    private readonly IUserContext _userContext;
    private readonly IConfiguration _configuration;
    private readonly IRepository<Models.RefreshToken> _refreshTokenRepo;

    public AuthController(
        IMediatorBus mediator,
        IMemoryCache memoryCache,
        ITokenService tokenService,
        IWebHostEnvironment env,
        IUserContext userContext,
        IConfiguration configuration,
        IRepository<Models.RefreshToken> refreshTokenRepo)
    {
        _mediator = mediator;
        _memoryCache = memoryCache;
        _tokenService = tokenService;
        _env = env;
        _userContext = userContext;
        _configuration = configuration;
        _refreshTokenRepo = refreshTokenRepo;
    }

    private async Task<string> IssueRefreshTokenAsync(string userId)
    {
        var tokenString = _tokenService.GenerateRefreshToken();
        await _refreshTokenRepo.CreateAsync(new Models.RefreshToken
        {
            Id = Guid.NewGuid().ToString(),
            UserId = userId,
            Token = tokenString,
            ExpiresAt = DateTime.UtcNow.AddDays(30),
            CreatedAt = DateTime.UtcNow
        });
        return tokenString;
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
            return Unauthorized(new { message = "E-mail ou senha incorretos." });
        }

        // SystemAdmin com 2FA ativado: emitir pending token e solicitar TOTP
        if (user.Role == Models.Roles.SystemAdmin && !string.IsNullOrEmpty(user.TwoFactorSecret))
        {
            var pendingToken = Guid.NewGuid().ToString("N");
            _memoryCache.Set($"totp_pending:{pendingToken}", user.Id!, TimeSpan.FromMinutes(5));
            return Ok(new AuthResponseDto { RequiresTotp = true, PendingToken = pendingToken });
        }

        var token = _tokenService.GenerateToken(user);
        var refreshToken = await IssueRefreshTokenAsync(user.Id!);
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
            return Unauthorized(new { message = "Código TOTP inválido ou sessão expirada." });

        var token = _tokenService.GenerateToken(user);
        var refreshToken = await IssueRefreshTokenAsync(user.Id!);
        var userDto = Mapper.Map<UserDto>(user);
        return Ok(new AuthResponseDto { User = userDto, Token = token, RefreshToken = refreshToken });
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
        var userId = _userContext.UserId;
        if (string.IsNullOrEmpty(userId))
            throw new Exceptions.BadRequestException("Identificação do usuário é necessária.");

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
        var userId = _userContext.UserId;
        if (string.IsNullOrEmpty(userId))
            throw new Exceptions.BadRequestException("Identificação do usuário é necessária.");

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
        var userId = _userContext.UserId;
        if (string.IsNullOrEmpty(userId))
            throw new Exceptions.BadRequestException("Identificação do usuário é necessária.");

        var requester = await _mediator.QueryAsync(new Features.Auth.GetUserByIdQuery(userId));
        if (requester?.Role != Models.Roles.SystemAdmin)
            throw new Exceptions.ForbiddenException("Apenas SystemAdmin pode desativar 2FA.");

        await _mediator.SendAsync(new Features.Auth.DisableTwoFactorCommand(userId));
        return Ok(new { message = "2FA desativado. Recomendamos ativar novamente assim que possível." });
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
            throw new Exceptions.ConflictException("Este e-mail já está cadastrado no sistema.");
        }

        string? familyId = null;
        if (!string.IsNullOrEmpty(request.FamilyCode))
        {
            var matchedFamily = await _mediator.QueryAsync(new GetFamilyByCodeQuery(request.FamilyCode.Trim()));
            if (matchedFamily == null)
            {
                throw new Exceptions.BadRequestException("Código de família inválido.");
            }
            familyId = matchedFamily.Id;
        }

        var superAdminEmails = _configuration.GetSection("SuperAdminEmails").Get<List<string>>()
            ?? new List<string> { "admin@homesync.com" };
        bool isSuperAdminEmail = superAdminEmails.Contains(cleanEmail, StringComparer.OrdinalIgnoreCase);
        var user = new User
        {
            Email = cleanEmail,
            Name = request.Name ?? cleanEmail.Split('@')[0],
            PictureUrl = null,
            Role = isSuperAdminEmail ? Roles.SystemAdmin : Roles.Member,
            PasswordHash = Helpers.PasswordHasher.HashPassword(request.Password),
            FamilyId = familyId,
            AllowedTabs = isSuperAdminEmail
                ? new List<string> { AllowedTabs.Recipes, AllowedTabs.Shopping, AllowedTabs.Pantry, AllowedTabs.Diet, AllowedTabs.Dashboard, AllowedTabs.RemoveMember }
                : new List<string> { AllowedTabs.Recipes, AllowedTabs.Shopping, AllowedTabs.Pantry, AllowedTabs.Diet, AllowedTabs.Dashboard }
        };
        await _mediator.SendAsync(new CreateUserCommand(user));

        var token = _tokenService.GenerateToken(user);
        var refreshToken = await IssueRefreshTokenAsync(user.Id!);
        var userDto = Mapper.Map<UserDto>(user);
        return Ok(new AuthResponseDto { User = userDto, Token = token, RefreshToken = refreshToken });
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
        if (string.IsNullOrEmpty(request.Name))
        {
            return await Login(new LoginRequest { Email = request.Email, Password = request.Password ?? "" });
        }
        else
        {
            var cleanEmail = request.Email.ToLowerInvariant().Trim();
            var existingUser = await _mediator.QueryAsync(new GetUserByEmailQuery(cleanEmail));
            if (existingUser != null)
            {
                return await Login(new LoginRequest { Email = request.Email, Password = request.Password ?? "" });
            }
            return await Register(new RegisterRequest { Email = request.Email, Password = request.Password ?? "", Name = request.Name, FamilyCode = request.FamilyCode });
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
            throw new Exceptions.BadRequestException("O login simulado via Google SSO está desativado em produção.");
        }

        return await Login(new LoginRequest { Email = request.Email ?? "sso-temp@homesync.com", Password = "" });
    }

    /// <summary>
    /// Renova o access token usando um refresh token válido. Implementa rotação: o token antigo é revogado e um novo par é emitido.
    /// </summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AuthResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthResponseDto>> RefreshToken([FromBody] DTOs.Requests.RefreshTokenRequest request)
    {
        var stored = await _refreshTokenRepo.FindOneAsync(
            rt => rt.Token == request.RefreshToken && !rt.IsRevoked);

        if (stored == null || stored.ExpiresAt <= DateTime.UtcNow)
        {
            return Unauthorized(new { message = "Refresh token inválido ou expirado." });
        }

        var user = await _mediator.QueryAsync(new GetUserByIdQuery(stored.UserId));
        if (user == null)
        {
            return Unauthorized(new { message = "Usuário não encontrado." });
        }

        stored.IsRevoked = true;
        await _refreshTokenRepo.UpdateAsync(stored.Id!, stored);

        var newAccessToken = _tokenService.GenerateToken(user);
        var newRefreshToken = await IssueRefreshTokenAsync(user.Id!);
        return Ok(new AuthResponseDto
        {
            User = Mapper.Map<UserDto>(user),
            Token = newAccessToken,
            RefreshToken = newRefreshToken
        });
    }

    /// <summary>
    /// Encerra a sessão revogando o refresh token fornecido.
    /// </summary>
    [HttpPost("logout")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Logout([FromBody] DTOs.Requests.RefreshTokenRequest request)
    {
        var stored = await _refreshTokenRepo.FindOneAsync(
            rt => rt.Token == request.RefreshToken && !rt.IsRevoked);

        if (stored != null)
        {
            stored.IsRevoked = true;
            await _refreshTokenRepo.UpdateAsync(stored.Id!, stored);
        }

        return Ok(new { message = "Sessão encerrada com sucesso." });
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
        var creatorUserId = _userContext.UserId;
        if (string.IsNullOrEmpty(creatorUserId))
        {
            throw new Exceptions.BadRequestException("Identificação do usuário é necessária.");
        }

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
        var userId = _userContext.UserId;
        if (string.IsNullOrEmpty(userId))
        {
            throw new Exceptions.BadRequestException("Identificação do usuário é necessária.");
        }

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
            throw new Exceptions.NotFoundException("Usuário alvo não encontrado.");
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
        var requestingUserId = _userContext.UserId;
        if (string.IsNullOrEmpty(requestingUserId))
        {
            throw new Exceptions.BadRequestException("Identificação do solicitante é necessária.");
        }

        var requester = await _mediator.QueryAsync(new GetUserByIdQuery(requestingUserId));
        if (requester == null)
        {
            throw new Exceptions.NotFoundException("Usuário solicitante não encontrado.");
        }

        bool isAllowed = false;
        if (requester.Role == Roles.SystemAdmin)
        {
            isAllowed = true;
        }
        else if (requester.Role == Roles.FamilyAdmin && requester.AllowedTabs.Contains(AllowedTabs.RemoveMember))
        {
            var targetUser = await _mediator.QueryAsync(new GetUserByIdQuery(id));
            if (targetUser != null && targetUser.FamilyId == requester.FamilyId)
            {
                isAllowed = true;
            }
        }

        if (!isAllowed)
        {
            throw new Exceptions.ForbiddenException("Apenas Administradores do Sistema ou Administradores da Família com a permissão específica podem remover membros.");
        }

        var user = await _mediator.QueryAsync(new GetUserByIdQuery(id));
        if (user == null)
        {
            throw new Exceptions.NotFoundException("Usuário alvo não encontrado.");
        }

        // Transferir cargo de admin antes de remover (se necessário)
        if (!string.IsNullOrEmpty(user.FamilyId) && user.Role == Roles.FamilyAdmin)
        {
            await _mediator.SendAsync(new HandleFamilyAdminTransferCommand(id, user.FamilyId));
        }

        user.FamilyId = null;
        user.Role = Roles.Member;
        // Resetar allowedTabs para o padrão de membro independente
        user.AllowedTabs = new List<string> { AllowedTabs.Recipes, AllowedTabs.Shopping, AllowedTabs.Pantry, AllowedTabs.Diet, AllowedTabs.Dashboard };
        await _mediator.SendAsync(new UpdateUserCommand(id, user));

        var cacheEntryOptions = new MemoryCacheEntryOptions()
            .SetAbsoluteExpiration(TimeSpan.FromMinutes(30));
        _memoryCache.Set(CacheKeys.GetUserPermissionsKey(id), (user.Role, user.AllowedTabs), cacheEntryOptions);

        return NoContent();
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
        string? requestingUserId = _userContext.UserId;

        if (string.IsNullOrEmpty(requestingUserId))
        {
            throw new Exceptions.BadRequestException("Identificação do solicitante é necessária.");
        }

        var user = await _mediator.QueryAsync(new GetUserByIdQuery(requestingUserId));
        if (user == null)
        {
            throw new Exceptions.NotFoundException("Usuário não encontrado.");
        }

        if (string.IsNullOrEmpty(user.PasswordHash) || !Helpers.PasswordHasher.VerifyPassword(request.CurrentPassword, user.PasswordHash))
        {
            throw new Exceptions.BadRequestException("Senha atual incorreta.");
        }

        user.PasswordHash = Helpers.PasswordHasher.HashPassword(request.NewPassword);
        await _mediator.SendAsync(new UpdateUserCommand(requestingUserId, user));

        return Ok(new { success = true, message = "Senha alterada com sucesso." });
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
        string? userId = _userContext.UserId;
        if (string.IsNullOrEmpty(userId))
        {
            throw new Exceptions.BadRequestException("Identificação do usuário é necessária.");
        }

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
        await _refreshTokenRepo.DeleteManyAsync(rt => rt.UserId == userId);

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
        string? userId = _userContext.UserId;
        if (string.IsNullOrEmpty(userId))
        {
            throw new Exceptions.BadRequestException("Identificação do usuário é necessária.");
        }

        var exportPackage = await _mediator.QueryAsync(new ExportUserDataQuery(userId));
        return Ok(exportPackage);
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
        string? userId = _userContext.UserId;
        if (string.IsNullOrEmpty(userId))
        {
            throw new Exceptions.BadRequestException("Identificação do usuário é necessária.");
        }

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

        var familyId = user.FamilyId;
        user.FamilyId = null;
        user.Role = Roles.Member;
        user.AllowedTabs = new List<string> { AllowedTabs.Recipes, AllowedTabs.Shopping, AllowedTabs.Pantry, AllowedTabs.Diet, AllowedTabs.Dashboard };

        await _mediator.SendAsync(new UpdateUserCommand(userId, user));
        _memoryCache.Remove(CacheKeys.GetUserPermissionsKey(userId));

        return OkMap<UserDto>(user);
    }
}
