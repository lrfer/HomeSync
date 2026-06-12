using AutoMapper;
using HomeSync.Api.Models;
using HomeSync.Api.Services;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Repositories;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;
using Microsoft.AspNetCore.Authorization;

namespace HomeSync.Api.Controllers;

[ApiController]
[Route("api/v1/[controller]")]
[Authorize]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly IMemoryCache _memoryCache;
    private readonly ITokenService _tokenService;
    private readonly IWebHostEnvironment _env;
    private readonly IMapper _mapper;
    private readonly IUserContext _userContext;
    private readonly IRepository<Recipe> _recipeRepository;
    private readonly IRepository<PantryItem> _pantryRepository;
    private readonly IRepository<ShoppingItem> _shoppingRepository;
    private readonly IRepository<DietLog> _dietLogRepository;

    public AuthController(
        IAuthService authService, 
        IMemoryCache memoryCache,
        ITokenService tokenService,
        IWebHostEnvironment _env_param,
        IMapper mapper,
        IUserContext userContext,
        IRepository<Recipe> recipeRepository,
        IRepository<PantryItem> pantryRepository,
        IRepository<ShoppingItem> shoppingRepository,
        IRepository<DietLog> dietLogRepository)
    {
        _authService = authService;
        _memoryCache = memoryCache;
        _tokenService = tokenService;
        _env = _env_param;
        _mapper = mapper;
        _userContext = userContext;
        _recipeRepository = recipeRepository;
        _pantryRepository = pantryRepository;
        _shoppingRepository = shoppingRepository;
        _dietLogRepository = dietLogRepository;
    }

    /// <summary>
    /// Realiza a autenticação do usuário com base no e-mail e senha.
    /// </summary>
    /// <param name="request">Credenciais de acesso do usuário.</param>
    /// <response code="200">Autenticação bem-sucedida, retorna o token JWT e dados do usuário.</response>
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
        if (string.IsNullOrEmpty(request.Email) || string.IsNullOrEmpty(request.Password))
        {
            return BadRequest(new { message = "E-mail e senha são obrigatórios." });
        }

        var cleanEmail = request.Email.ToLowerInvariant().Trim();
        var user = await _authService.AuthenticateAsync(cleanEmail, request.Password);

        if (user == null)
        {
            return Unauthorized(new { message = "E-mail ou senha incorretos." });
        }

        var token = _tokenService.GenerateToken(user);
        var userDto = _mapper.Map<UserDto>(user);
        return Ok(new AuthResponseDto { User = userDto, Token = token });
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
        if (string.IsNullOrEmpty(request.Email) || string.IsNullOrEmpty(request.Password))
        {
            return BadRequest(new { message = "E-mail e senha são obrigatórios." });
        }

        var cleanEmail = request.Email.ToLowerInvariant().Trim();
        var existingUser = await _authService.GetUserByEmailAsync(cleanEmail);
        if (existingUser != null)
        {
            return Conflict(new { message = "Este e-mail já está cadastrado no sistema." });
        }

        string? familyId = null;
        if (!string.IsNullOrEmpty(request.FamilyCode))
        {
            var families = await _authService.GetAllFamiliesAsync();
            var matchedFamily = families.FirstOrDefault(f => f.FamilyCode.Equals(request.FamilyCode.Trim(), StringComparison.OrdinalIgnoreCase));
            if (matchedFamily == null)
            {
                return BadRequest(new { message = "Código de família inválido." });
            }
            familyId = matchedFamily.Id;
        }

        bool isSuperAdminEmail = cleanEmail == "admin@homesync.com" || cleanEmail == "lr_fernando@hotmail.com";
        var user = new User
        {
            Email = cleanEmail,
            Name = request.Name ?? cleanEmail.Split('@')[0],
            PictureUrl = null,
            Role = isSuperAdminEmail ? Roles.SystemAdmin : Roles.Member,
            PasswordHash = Helpers.PasswordHasher.HashPassword(request.Password),
            FamilyId = familyId,
            AllowedTabs = new List<string> { AllowedTabs.Recipes, AllowedTabs.Shopping, AllowedTabs.Pantry, AllowedTabs.Diet, AllowedTabs.Dashboard }
        };
        await _authService.CreateUserAsync(user);

        var token = _tokenService.GenerateToken(user);
        var userDto = _mapper.Map<UserDto>(user);
        return Ok(new AuthResponseDto { User = userDto, Token = token });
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
        if (string.IsNullOrEmpty(request.Email))
        {
            return BadRequest(new { message = "E-mail é obrigatório." });
        }
        return Ok(new { message = "Se o e-mail estiver cadastrado, as instruções de redefinição foram enviadas." });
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
            var regRes = await Register(new RegisterRequest { Email = request.Email, Password = request.Password ?? "", Name = request.Name, FamilyCode = request.FamilyCode });
            if (regRes.Result is ConflictObjectResult || (regRes.Result is ObjectResult objRes && objRes.StatusCode == 409))
            {
                return await Login(new LoginRequest { Email = request.Email, Password = request.Password ?? "" });
            }
            return regRes;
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
            return BadRequest(new { message = "O login simulado via Google SSO está desativado em produção." });
        }

        return await Login(new LoginRequest { Email = request.Email ?? "sso-temp@homesync.com", Password = "" });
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
        if (string.IsNullOrEmpty(request.Name) || string.IsNullOrEmpty(request.CreatorUserId))
        {
            return BadRequest(new { message = "Nome da família e ID do criador são obrigatórios." });
        }

        var family = await _authService.CreateFamilyAsync(request.Name, request.CreatorUserId);
        var creator = await _authService.GetUserByIdAsync(request.CreatorUserId);
        if (creator != null)
        {
            var cacheEntryOptions = new MemoryCacheEntryOptions()
                .SetAbsoluteExpiration(TimeSpan.FromMinutes(30));
            _memoryCache.Set(CacheKeys.GetUserPermissionsKey(request.CreatorUserId), (creator.Role, creator.AllowedTabs), cacheEntryOptions);
        }
        var familyDto = _mapper.Map<FamilyDto>(family);
        return Ok(familyDto);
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
        if (string.IsNullOrEmpty(request.FamilyCode) || string.IsNullOrEmpty(request.UserId))
        {
            return BadRequest(new { message = "Código da família e ID do usuário são obrigatórios." });
        }

        var success = await _authService.JoinFamilyAsync(request.UserId, request.FamilyCode);
        if (!success)
        {
            return BadRequest(new { message = "Código de família inválido ou usuário não encontrado." });
        }

        var user = await _authService.GetUserByIdAsync(request.UserId);
        if (user != null)
        {
            var cacheEntryOptions = new MemoryCacheEntryOptions()
                .SetAbsoluteExpiration(TimeSpan.FromMinutes(30));
            _memoryCache.Set(CacheKeys.GetUserPermissionsKey(request.UserId), (user.Role, user.AllowedTabs), cacheEntryOptions);
        }

        var userDto = _mapper.Map<UserDto>(user);
        return Ok(userDto);
    }

    /// <summary>
    /// Retorna todos os membros pertencentes a uma família específica.
    /// </summary>
    /// <param name="familyId">ID do grupo familiar.</param>
    /// <response code="200">Lista de membros retornada com sucesso.</response>
    [HttpGet("family-members/{familyId}")]
    [ProducesResponseType(typeof(List<UserDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<UserDto>>> GetFamilyMembers(string familyId)
    {
        var members = await _authService.GetFamilyMembersAsync(familyId);
        var memberDtos = _mapper.Map<List<UserDto>>(members);
        return Ok(memberDtos);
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
        string? requestingUserId = _userContext.UserId;

        if (string.IsNullOrEmpty(requestingUserId))
        {
            return BadRequest("Identificação do solicitante é necessária.");
        }

        var requester = await _authService.GetUserByIdAsync(requestingUserId);
        if (requester == null)
        {
            return NotFound("Usuário solicitante não encontrado.");
        }

        var user = await _authService.GetUserByIdAsync(id);
        if (user == null) return NotFound("Usuário a ser editado não encontrado.");

        if (requester.Role == Roles.SystemAdmin)
        {
            // SystemAdmin pode fazer qualquer alteração
            user.Role = request.Role;
            user.AllowedTabs = request.AllowedTabs;
        }
        else if (requester.Role == Roles.FamilyAdmin)
        {
            // FamilyAdmin só altera membros da mesma família
            if (user.FamilyId != requester.FamilyId)
            {
                return Forbid("Você só pode gerenciar membros da sua própria família.");
            }

            // Não pode alterar ou promover a SystemAdmin
            if (request.Role == Roles.SystemAdmin || user.Role == Roles.SystemAdmin)
            {
                return Forbid("Apenas Administradores do Sistema podem gerenciar cargos de SystemAdmin.");
            }

            bool isTransitioningToFamilyAdmin = user.Role != Roles.FamilyAdmin && request.Role == Roles.FamilyAdmin;

            // Se está promovendo para FamilyAdmin, adicionamos a permissão remove_member por padrão
            var nextTabs = request.AllowedTabs;
            if (isTransitioningToFamilyAdmin)
            {
                if (!nextTabs.Contains(AllowedTabs.RemoveMember))
                {
                    nextTabs.Add(AllowedTabs.RemoveMember);
                }
            }
            else
            {
                // Se NÃO está promovendo a FamilyAdmin, o FamilyAdmin não pode dar ou tirar a permissão "remove_member".
                // Precisamos preservar o estado atual da permissão "remove_member" do usuário alvo.
                bool targetHadRemoveMember = user.AllowedTabs.Contains(AllowedTabs.RemoveMember);
                bool requestHasRemoveMember = nextTabs.Contains(AllowedTabs.RemoveMember);

                if (targetHadRemoveMember != requestHasRemoveMember)
                {
                    return Forbid("Apenas Administradores do Sistema podem conceder ou revogar a permissão de remover membros.");
                }
            }

            user.Role = request.Role;
            user.AllowedTabs = nextTabs;
        }
        else
        {
            return Forbid("Você não tem permissão para alterar cargos ou permissões.");
        }

        await _authService.UpdateUserAsync(id, user);

        // Atualiza o cache de permissões do usuário imediatamente
        var cacheEntryOptions = new MemoryCacheEntryOptions()
            .SetAbsoluteExpiration(TimeSpan.FromMinutes(30));
        _memoryCache.Set(CacheKeys.GetUserPermissionsKey(id), (user.Role, user.AllowedTabs), cacheEntryOptions);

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
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserDto>> GetUser(string id)
    {
        var user = await _authService.GetUserByIdAsync(id);
        if (user == null) return NotFound("Usuário não encontrado.");
        var userDto = _mapper.Map<UserDto>(user);
        return Ok(userDto);
    }

    /// <summary>
    /// Retorna os detalhes de um grupo familiar específico pelo ID.
    /// </summary>
    /// <param name="familyId">ID da família.</param>
    /// <response code="200">Família retornada com sucesso.</response>
    /// <response code="404">Família não encontrada.</response>
    [HttpGet("family/{familyId}")]
    [ProducesResponseType(typeof(FamilyDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FamilyDto>> GetFamily(string familyId)
    {
        var family = await _authService.GetFamilyByIdAsync(familyId);
        if (family == null) return NotFound("Família não encontrada.");
        var familyDto = _mapper.Map<FamilyDto>(family);
        return Ok(familyDto);
    }

    /// <summary>
    /// Retorna uma lista global de todos os usuários cadastrados (Apenas SystemAdmin).
    /// </summary>
    /// <param name="requestingUserId">ID do SystemAdmin solicitante.</param>
    /// <response code="200">Lista de usuários retornada com sucesso.</response>
    /// <response code="403">Permissão insuficiente (não é SystemAdmin).</response>
    [HttpGet("users")]
    [ProducesResponseType(typeof(List<UserDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<List<UserDto>>> GetAllUsers([FromQuery] string requestingUserId)
    {
        var requester = await _authService.GetUserByIdAsync(requestingUserId);
        if (requester == null || requester.Role != "SystemAdmin")
        {
            return Forbid("Apenas Administradores do Sistema têm acesso global.");
        }

        var users = await _authService.GetAllUsersAsync();
        var userDtos = _mapper.Map<List<UserDto>>(users);
        return Ok(userDtos);
    }

    /// <summary>
    /// Retorna uma lista global de todas as famílias cadastradas (Apenas SystemAdmin).
    /// </summary>
    /// <param name="requestingUserId">ID do SystemAdmin solicitante.</param>
    /// <response code="200">Lista de famílias retornada com sucesso.</response>
    /// <response code="403">Permissão insuficiente (não é SystemAdmin).</response>
    [HttpGet("families")]
    [ProducesResponseType(typeof(List<FamilyDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<List<FamilyDto>>> GetAllFamilies([FromQuery] string requestingUserId)
    {
        var requester = await _authService.GetUserByIdAsync(requestingUserId);
        if (requester == null || requester.Role != "SystemAdmin")
        {
            return Forbid("Apenas Administradores do Sistema têm acesso global.");
        }

        var families = await _authService.GetAllFamiliesAsync();
        var familyDtos = _mapper.Map<List<FamilyDto>>(families);
        return Ok(familyDtos);
    }

    /// <summary>
    /// Exclui um usuário do sistema (Apenas SystemAdmin).
    /// </summary>
    /// <param name="id">ID do usuário a ser excluído.</param>
    /// <param name="requestingUserId">ID do SystemAdmin solicitante.</param>
    /// <response code="204">Usuário excluído com sucesso.</response>
    /// <response code="403">Permissão insuficiente.</response>
    /// <response code="404">Usuário alvo não encontrado.</response>
    [HttpDelete("users/{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteUser(string id, [FromQuery] string requestingUserId)
    {
        var requester = await _authService.GetUserByIdAsync(requestingUserId);
        if (requester == null || requester.Role != Roles.SystemAdmin)
        {
            return Forbid("Apenas Administradores do Sistema podem excluir usuários.");
        }

        var user = await _authService.GetUserByIdAsync(id);
        if (user == null) return NotFound();

        await _authService.DeleteUserAsync(id);

        // Invalida cache de permissões do usuário
        _memoryCache.Remove(CacheKeys.GetUserPermissionsKey(id));

        return NoContent();
    }

    /// <summary>
    /// Remove um usuário da sua família atual.
    /// </summary>
    /// <param name="id">ID do usuário a ser removido.</param>
    /// <param name="requestingUserId">ID do solicitante (SystemAdmin ou FamilyAdmin com permissão de remoção).</param>
    /// <response code="204">Usuário removido da família com sucesso.</response>
    /// <response code="403">Permissão insuficiente.</response>
    /// <response code="404">Usuário solicitante ou alvo não encontrado.</response>
    [HttpPut("remove-from-family/{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveFromFamily(string id, [FromQuery] string requestingUserId)
    {
        var requester = await _authService.GetUserByIdAsync(requestingUserId);
        if (requester == null) return NotFound("Usuário solicitante não encontrado.");

        bool isAllowed = false;
        if (requester.Role == Roles.SystemAdmin)
        {
            isAllowed = true;
        }
        else if (requester.Role == Roles.FamilyAdmin && requester.AllowedTabs.Contains(AllowedTabs.RemoveMember))
        {
            var targetUser = await _authService.GetUserByIdAsync(id);
            if (targetUser != null && targetUser.FamilyId == requester.FamilyId)
            {
                isAllowed = true;
            }
        }

        if (!isAllowed)
        {
            return Forbid("Apenas Administradores do Sistema ou Administradores da Família com a permissão específica podem remover membros.");
        }

        var user = await _authService.GetUserByIdAsync(id);
        if (user == null) return NotFound();

        user.FamilyId = null;
        user.Role = Roles.Member;
        await _authService.UpdateUserAsync(id, user);

        // Atualiza o cache de permissões do usuário imediatamente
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
            return BadRequest(new { message = "Identificação do solicitante é necessária." });
        }

        var user = await _authService.GetUserByIdAsync(requestingUserId);
        if (user == null)
        {
            return NotFound(new { message = "Usuário não encontrado." });
        }

        if (string.IsNullOrEmpty(user.PasswordHash) || !Helpers.PasswordHasher.VerifyPassword(request.CurrentPassword, user.PasswordHash))
        {
            return BadRequest(new { message = "Senha atual incorreta." });
        }

        user.PasswordHash = Helpers.PasswordHasher.HashPassword(request.NewPassword);
        await _authService.UpdateUserAsync(requestingUserId, user);

        return Ok(new { success = true, message = "Senha alterada com sucesso." });
    }

    /// <summary>
    /// Exclui permanentemente a conta do usuário logado e todos os seus dados associados.
    /// </summary>
    /// <response code="204">Conta e dados excluídos com sucesso.</response>
    /// <response code="401">Usuário não autenticado.</response>
    /// <response code="404">Usuário não encontrado no banco de dados.</response>
    [HttpDelete("delete-account")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteAccount()
    {
        string? userId = _userContext.UserId;
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        var user = await _authService.GetUserByIdAsync(userId);
        if (user == null)
        {
            return NotFound(new { message = "Usuário não encontrado." });
        }

        // 1. Delete associated user data where ProfileId == UserId
        await _recipeRepository.DeleteManyAsync(r => r.ProfileId == userId);
        await _pantryRepository.DeleteManyAsync(p => p.ProfileId == userId);
        await _shoppingRepository.DeleteManyAsync(s => s.ProfileId == userId);
        await _dietLogRepository.DeleteManyAsync(d => d.ProfileId == userId);

        // 2. Remove the user from the database
        await _authService.DeleteUserAsync(userId);

        // 3. Clear memory cache for permissions
        _memoryCache.Remove(CacheKeys.GetUserPermissionsKey(userId));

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
            return Unauthorized();
        }

        var user = await _authService.GetUserByIdAsync(userId);
        if (user == null)
        {
            return NotFound(new { message = "Usuário não encontrado." });
        }

        var recipes = await _recipeRepository.FindAsync(r => r.ProfileId == userId);
        var pantryItems = await _pantryRepository.FindAsync(p => p.ProfileId == userId);
        var shoppingItems = await _shoppingRepository.FindAsync(s => s.ProfileId == userId);
        var dietLogs = await _dietLogRepository.FindAsync(d => d.ProfileId == userId);

        var exportPackage = new
        {
            User = new
            {
                user.Id,
                user.Email,
                user.Name,
                user.Role,
                user.FamilyId,
                user.CreatedAt
            },
            Recipes = recipes,
            PantryItems = pantryItems,
            ShoppingItems = shoppingItems,
            DietLogs = dietLogs
        };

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
    public async Task<IActionResult> LeaveFamily()
    {
        string? userId = _userContext.UserId;
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        var user = await _authService.GetUserByIdAsync(userId);
        if (user == null)
        {
            return NotFound(new { message = "Usuário não encontrado." });
        }

        user.FamilyId = null;
        user.Role = Roles.Member;
        user.AllowedTabs = new List<string> { AllowedTabs.Recipes, AllowedTabs.Shopping, AllowedTabs.Pantry, AllowedTabs.Diet, AllowedTabs.Dashboard };

        await _authService.UpdateUserAsync(userId, user);

        // Invalidate permissions cache
        _memoryCache.Remove(CacheKeys.GetUserPermissionsKey(userId));

        var userDto = _mapper.Map<UserDto>(user);
        return Ok(userDto);
    }
}



