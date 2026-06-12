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
[Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("LoginPolicy")]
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

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthResponseDto>> Login([FromBody] LoginRequest request)
    {
        if (string.IsNullOrEmpty(request.Email) || string.IsNullOrEmpty(request.Password))
        {
            return BadRequest(new { message = "E-mail e senha são obrigatórios." });
        }

        var cleanEmail = request.Email.ToLowerInvariant().Trim();
        var user = await _authService.GetUserByEmailAsync(cleanEmail);

        // Auto-seed do superadmin se ele não existir
        if (user == null && cleanEmail == "lr_fernando@hotmail.com")
        {
            user = new User
            {
                Email = cleanEmail,
                Name = "Fernando Admin",
                Role = "SystemAdmin",
                PasswordHash = Helpers.PasswordHasher.HashPassword("85245613zaQ*"),
                AllowedTabs = new List<string> { "recipes", "shopping", "pantry", "diet", "dashboard" }
            };
            await _authService.CreateUserAsync(user);
        }

        if (user == null || string.IsNullOrEmpty(user.PasswordHash) ||
            !Helpers.PasswordHasher.VerifyPassword(request.Password, user.PasswordHash))
        {
            return Unauthorized(new { message = "E-mail ou senha incorretos." });
        }

        bool isSuperAdminEmail = cleanEmail == "admin@homesync.com" || cleanEmail == "lr_fernando@hotmail.com";
        if (isSuperAdminEmail && user.Role != "SystemAdmin")
        {
            user.Role = "SystemAdmin";
            await _authService.UpdateUserAsync(user.Id!, user);
            _memoryCache.Remove($"UserPerms_{user.Id}");
        }

        var token = _tokenService.GenerateToken(user);
        var userDto = _mapper.Map<UserDto>(user);
        return Ok(new AuthResponseDto { User = userDto, Token = token });
    }

    [HttpPost("register")]
    [AllowAnonymous]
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
            Role = isSuperAdminEmail ? "SystemAdmin" : "Member",
            PasswordHash = Helpers.PasswordHasher.HashPassword(request.Password),
            FamilyId = familyId,
            AllowedTabs = new List<string> { "recipes", "shopping", "pantry", "diet", "dashboard" }
        };
        await _authService.CreateUserAsync(user);

        var token = _tokenService.GenerateToken(user);
        var userDto = _mapper.Map<UserDto>(user);
        return Ok(new AuthResponseDto { User = userDto, Token = token });
    }

    [HttpPost("forgot-password")]
    [AllowAnonymous]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request)
    {
        if (string.IsNullOrEmpty(request.Email))
        {
            return BadRequest(new { message = "E-mail é obrigatório." });
        }
        return Ok(new { message = "Se o e-mail estiver cadastrado, as instruções de redefinição foram enviadas." });
    }

    [HttpPost("login-basic")]
    [AllowAnonymous]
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

    [HttpPost("google-login")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthResponseDto>> GoogleLogin([FromBody] GoogleLoginRequest request)
    {
        if (!_env.IsDevelopment())
        {
            return BadRequest(new { message = "O login simulado via Google SSO está desativado em produção." });
        }

        return await Login(new LoginRequest { Email = request.Email ?? "sso-temp@homesync.com", Password = "" });
    }

    [HttpPost("create-family")]
    public async Task<ActionResult<FamilyDto>> CreateFamily([FromBody] CreateFamilyRequest request)
    {
        if (string.IsNullOrEmpty(request.Name) || string.IsNullOrEmpty(request.CreatorUserId))
        {
            return BadRequest("Nome da família e ID do criador são obrigatórios.");
        }

        var family = await _authService.CreateFamilyAsync(request.Name, request.CreatorUserId);
        var creator = await _authService.GetUserByIdAsync(request.CreatorUserId);
        if (creator != null)
        {
            var cacheEntryOptions = new MemoryCacheEntryOptions()
                .SetAbsoluteExpiration(TimeSpan.FromMinutes(30));
            _memoryCache.Set($"UserPerms_{request.CreatorUserId}", (creator.Role, creator.AllowedTabs), cacheEntryOptions);
        }
        var familyDto = _mapper.Map<FamilyDto>(family);
        return Ok(familyDto);
    }

    [HttpPost("join-family")]
    public async Task<ActionResult<UserDto>> JoinFamily([FromBody] JoinFamilyRequest request)
    {
        if (string.IsNullOrEmpty(request.FamilyCode) || string.IsNullOrEmpty(request.UserId))
        {
            return BadRequest("Código da família e ID do usuário são obrigatórios.");
        }

        var success = await _authService.JoinFamilyAsync(request.UserId, request.FamilyCode);
        if (!success)
        {
            return BadRequest("Código de família inválido ou usuário não encontrado.");
        }

        var user = await _authService.GetUserByIdAsync(request.UserId);
        if (user != null)
        {
            var cacheEntryOptions = new MemoryCacheEntryOptions()
                .SetAbsoluteExpiration(TimeSpan.FromMinutes(30));
            _memoryCache.Set($"UserPerms_{request.UserId}", (user.Role, user.AllowedTabs), cacheEntryOptions);
        }
        var userDto = _mapper.Map<UserDto>(user);
        return Ok(userDto);
    }

    [HttpGet("family-members/{familyId}")]
    public async Task<ActionResult<List<UserDto>>> GetFamilyMembers(string familyId)
    {
        var members = await _authService.GetFamilyMembersAsync(familyId);
        var memberDtos = _mapper.Map<List<UserDto>>(members);
        return Ok(memberDtos);
    }

    [HttpPut("update-member-role/{id}")]
    public async Task<IActionResult> UpdateMemberRole(string id, [FromBody] UpdateMemberRequest request)
    {
        string? requestingUserId = _userContext.UserId 
            ?? Request.Headers["X-User-Id"].ToString() 
            ?? Request.Query["requestingUserId"].ToString();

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

        if (requester.Role == "SystemAdmin")
        {
            // SystemAdmin pode fazer qualquer alteração
            user.Role = request.Role;
            user.AllowedTabs = request.AllowedTabs;
        }
        else if (requester.Role == "FamilyAdmin")
        {
            // FamilyAdmin só altera membros da mesma família
            if (user.FamilyId != requester.FamilyId)
            {
                return Forbid("Você só pode gerenciar membros da sua própria família.");
            }

            // Não pode alterar ou promover a SystemAdmin
            if (request.Role == "SystemAdmin" || user.Role == "SystemAdmin")
            {
                return Forbid("Apenas Administradores do Sistema podem gerenciar cargos de SystemAdmin.");
            }

            bool isTransitioningToFamilyAdmin = user.Role != "FamilyAdmin" && request.Role == "FamilyAdmin";

            // Se está promovendo para FamilyAdmin, adicionamos a permissão remove_member por padrão
            var nextTabs = request.AllowedTabs;
            if (isTransitioningToFamilyAdmin)
            {
                if (!nextTabs.Contains("remove_member"))
                {
                    nextTabs.Add("remove_member");
                }
            }
            else
            {
                // Se NÃO está promovendo a FamilyAdmin, o FamilyAdmin não pode dar ou tirar a permissão "remove_member".
                // Precisamos preservar o estado atual da permissão "remove_member" do usuário alvo.
                bool targetHadRemoveMember = user.AllowedTabs.Contains("remove_member");
                bool requestHasRemoveMember = nextTabs.Contains("remove_member");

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
        _memoryCache.Set($"UserPerms_{id}", (user.Role, user.AllowedTabs), cacheEntryOptions);

        return NoContent();
    }

    [HttpGet("user/{id}")]
    public async Task<ActionResult<UserDto>> GetUser(string id)
    {
        var user = await _authService.GetUserByIdAsync(id);
        if (user == null) return NotFound("Usuário não encontrado.");
        var userDto = _mapper.Map<UserDto>(user);
        return Ok(userDto);
    }

    [HttpGet("family/{familyId}")]
    public async Task<ActionResult<FamilyDto>> GetFamily(string familyId)
    {
        var family = await _authService.GetFamilyByIdAsync(familyId);
        if (family == null) return NotFound("Família não encontrada.");
        var familyDto = _mapper.Map<FamilyDto>(family);
        return Ok(familyDto);
    }

    [HttpGet("users")]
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

    [HttpGet("families")]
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

    [HttpDelete("users/{id}")]
    public async Task<IActionResult> DeleteUser(string id, [FromQuery] string requestingUserId)
    {
        var requester = await _authService.GetUserByIdAsync(requestingUserId);
        if (requester == null || requester.Role != "SystemAdmin")
        {
            return Forbid("Apenas Administradores do Sistema podem excluir usuários.");
        }

        var user = await _authService.GetUserByIdAsync(id);
        if (user == null) return NotFound();

        await _authService.DeleteUserAsync(id);

        // Invalida cache de permissões do usuário
        _memoryCache.Remove($"UserPerms_{id}");

        return NoContent();
    }

    [HttpPut("remove-from-family/{id}")]
    public async Task<IActionResult> RemoveFromFamily(string id, [FromQuery] string requestingUserId)
    {
        var requester = await _authService.GetUserByIdAsync(requestingUserId);
        if (requester == null) return NotFound("Usuário solicitante não encontrado.");

        bool isAllowed = false;
        if (requester.Role == "SystemAdmin")
        {
            isAllowed = true;
        }
        else if (requester.Role == "FamilyAdmin" && requester.AllowedTabs.Contains("remove_member"))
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
        user.Role = "Member";
        await _authService.UpdateUserAsync(id, user);

        // Atualiza o cache de permissões do usuário imediatamente
        var cacheEntryOptions = new MemoryCacheEntryOptions()
            .SetAbsoluteExpiration(TimeSpan.FromMinutes(30));
        _memoryCache.Set($"UserPerms_{id}", (user.Role, user.AllowedTabs), cacheEntryOptions);

        return NoContent();
    }

    [HttpPut("change-password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
    {
        string? requestingUserId = _userContext.UserId 
            ?? Request.Headers["X-User-Id"].ToString() 
            ?? Request.Query["requestingUserId"].ToString();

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

    [HttpDelete("delete-account")]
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
        _memoryCache.Remove($"UserPerms_{userId}");

        return NoContent();
    }

    [HttpGet("export-data")]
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

    [HttpPut("leave-family")]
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
        user.Role = "Member";
        user.AllowedTabs = new List<string> { "recipes", "shopping", "pantry", "diet", "dashboard" };

        await _authService.UpdateUserAsync(userId, user);

        // Invalidate permissions cache
        _memoryCache.Remove($"UserPerms_{userId}");

        var userDto = _mapper.Map<UserDto>(user);
        return Ok(userDto);
    }
}

public class LoginBasicRequest
{
    public string Email { get; set; } = string.Empty;
    public string? Name { get; set; }
    public string? Password { get; set; }
    public string? FamilyCode { get; set; }
}

public class LoginRequest
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

public class RegisterRequest
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string? Name { get; set; }
    public string? FamilyCode { get; set; }
}

public class ForgotPasswordRequest
{
    public string Email { get; set; } = string.Empty;
}

public class GoogleLoginRequest
{
    public string IdToken { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Name { get; set; }
}

public class CreateFamilyRequest
{
    public string Name { get; set; } = string.Empty;
    public string CreatorUserId { get; set; } = string.Empty;
}

public class JoinFamilyRequest
{
    public string FamilyCode { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
}

public class UpdateMemberRequest
{
    public string Role { get; set; } = "Member";
    public List<string> AllowedTabs { get; set; } = new();
}

public class ChangePasswordRequest
{
    public string CurrentPassword { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;
}
