using HomeSync.Api.Features.Auth.Commands;
using FluentAssertions;
using HomeSync.Api.Controllers;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Features.Auth;
using HomeSync.Api.Models;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Services;
using Microsoft.AspNetCore.Hosting;
using HomeSync.Api.Services;
using HomeSync.Api.Services.Implementations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace HomeSync.Api.Tests.Controllers;

public class AuthControllerTests : ControllerTestBase
{
    private readonly Mock<ITokenService> _tokenServiceMock = new();
    private readonly Mock<IUserContext> _userContextMock = new();
    private readonly Mock<IWebHostEnvironment> _envMock = new();
    private readonly IDistributedCache _memoryCache =
        new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
    private readonly IUserPermissionsCache _permsCache;
    private readonly IConfiguration _configuration;
    private readonly AuthController _sut;
    // Endpoints de família foram movidos para FamilyController (mesmo prefixo api/v1/auth).
    private readonly FamilyController _familyController;

    public AuthControllerTests()
    {
        _configuration = new ConfigurationBuilder().Build();

        _tokenServiceMock.Setup(t => t.GenerateToken(It.IsAny<User>())).Returns("jwt-token");
        _tokenServiceMock.Setup(t => t.GenerateRefreshToken()).Returns("refresh-token");

        _sut = new AuthController(
            MediatorMock.Object,
            _memoryCache,
            _tokenServiceMock.Object,
            _envMock.Object,
            _configuration,
            new HomeSync.Api.Features.Auth.Services.LoginAttemptTracker(_memoryCache));

        SetupControllerContext(_sut);

        _permsCache = new UserPermissionsCache(_memoryCache, NullLogger<UserPermissionsCache>.Instance);

        _familyController = new FamilyController(
            MediatorMock.Object,
            _permsCache,
            _userContextMock.Object);

        SetupControllerContext(_familyController);
    }

    // ──── Login ────

    [Fact]
    public async Task Login_CredenciaisValidas_Retorna200ComToken()
    {
        var user = new User { Id = "u1", Email = "user@test.com", Role = Roles.Member, AllowedTabs = [] };
        MediatorMock.Setup(m => m.SendAsync(It.IsAny<AuthenticateUserCommand>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(user);

        var result = await _sut.Login(new LoginRequest { Email = "user@test.com", Password = "senha123" });

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        var dto = ok.Value.Should().BeOfType<AuthResponseDto>().Subject;
        dto.Token.Should().Be("jwt-token");
        dto.RequiresTotp.Should().BeFalse();
    }

    [Fact]
    public async Task Login_CredenciaisInvalidas_Retorna401()
    {
        MediatorMock.Setup(m => m.SendAsync(It.IsAny<AuthenticateUserCommand>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync((User?)null);

        var result = await _sut.Login(new LoginRequest { Email = "errado@test.com", Password = "errada" });

        result.Result.Should().BeOfType<UnauthorizedObjectResult>();
    }

    [Fact]
    public async Task Login_AdminCom2FA_RetornaRequiresTotp()
    {
        var admin = new User
        {
            Id = "admin-1",
            Email = "admin@test.com",
            Role = Roles.SystemAdmin,
            TwoFactorSecret = "SECRET123",
            AllowedTabs = []
        };
        MediatorMock.Setup(m => m.SendAsync(It.IsAny<AuthenticateUserCommand>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(admin);

        var result = await _sut.Login(new LoginRequest { Email = "admin@test.com", Password = "admin123" });

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        var dto = ok.Value.Should().BeOfType<AuthResponseDto>().Subject;
        dto.RequiresTotp.Should().BeTrue();
        dto.PendingToken.Should().NotBeNullOrEmpty();
    }

    // ──── Register ────

    [Fact]
    public async Task Register_EmailDuplicado_LancaConflictException()
    {
        var existing = new User { Id = "u1", Email = "duplicado@test.com" };
        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetUserByEmailQuery>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(existing);

        var act = async () => await _sut.Register(new RegisterRequest
        {
            Email = "duplicado@test.com",
            Password = "senha123",
            Name = "Duplicado"
        });

        await act.Should().ThrowAsync<Exceptions.ConflictException>();
    }

    [Fact]
    public async Task Register_EmailNovo_Retorna200ComToken()
    {
        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetUserByEmailQuery>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync((User?)null);

        var createdUser = new User
        {
            Id = "u-novo",
            Email = "novo@test.com",
            Role = Roles.Member,
            AllowedTabs = []
        };
        MediatorMock.Setup(m => m.SendAsync(It.IsAny<CreateUserCommand>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(createdUser);

        var result = await _sut.Register(new RegisterRequest
        {
            Email = "novo@test.com",
            Password = "senha123",
            Name = "Novo Usuário"
        });

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        var dto = ok.Value.Should().BeOfType<AuthResponseDto>().Subject;
        dto.Token.Should().Be("jwt-token");
    }

    [Fact]
    public async Task Register_CodigoDeFamiliaInvalido_LancaBadRequestException()
    {
        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetUserByEmailQuery>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync((User?)null);
        MediatorMock.Setup(m => m.SendAsync(It.IsAny<CreateUserCommand>(), It.IsAny<CancellationToken>()))
                    .ThrowsAsync(new Exceptions.BadRequestException("error.invalidFamilyCode"));

        var act = async () => await _sut.Register(new RegisterRequest
        {
            Email = "novo@test.com",
            Password = "senha123",
            Name = "Novo Usuário",
            FamilyCode = "CODIGO-INVALIDO"
        });

        await act.Should().ThrowAsync<Exceptions.BadRequestException>();
    }

    // ──── CreateFamily ────

    [Fact]
    public async Task CreateFamily_UsuarioAutenticado_Retorna200ComFamilia()
    {
        var family = new Family { Id = "fam-1", Name = "Família Rosa", FamilyCode = "ROSA123" };
        var creator = new User { Id = "u1", Role = Roles.Member, AllowedTabs = [] };
        _userContextMock.Setup(u => u.UserId).Returns("u1");
        MediatorMock.Setup(m => m.SendAsync(It.IsAny<CreateFamilyCommand>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(family);
        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetUserByIdQuery>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(creator);

        var result = await _familyController.CreateFamily(new CreateFamilyRequest { Name = "Família Rosa" });

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().BeOfType<FamilyDto>().Which.Name.Should().Be("Família Rosa");
    }

    [Fact]
    public async Task CreateFamily_SemUserId_LancaBadRequestException()
    {
        _userContextMock.Setup(u => u.UserId).Returns((string?)null);

        var act = async () => await _familyController.CreateFamily(new CreateFamilyRequest { Name = "Test" });

        await act.Should().ThrowAsync<Exceptions.BadRequestException>();
    }

    // ──── JoinFamily ────

    [Fact]
    public async Task JoinFamily_CodigoValido_Retorna200ComUsuario()
    {
        var user = new User { Id = "u1", Email = "user@test.com", Role = Roles.Member, AllowedTabs = [] };
        _userContextMock.Setup(u => u.UserId).Returns("u1");
        MediatorMock.Setup(m => m.SendAsync(It.IsAny<JoinFamilyCommand>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(true);
        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetUserByIdQuery>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(user);

        var result = await _familyController.JoinFamily(new JoinFamilyRequest { FamilyCode = "FAMILIA-XYZ" });

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().BeOfType<UserDto>().Which.Email.Should().Be("user@test.com");
    }

    [Fact]
    public async Task JoinFamily_CodigoInvalido_LancaBadRequestException()
    {
        _userContextMock.Setup(u => u.UserId).Returns("u1");
        MediatorMock.Setup(m => m.SendAsync(It.IsAny<JoinFamilyCommand>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(false);

        var act = async () => await _familyController.JoinFamily(new JoinFamilyRequest { FamilyCode = "INVALIDO" });

        await act.Should().ThrowAsync<Exceptions.BadRequestException>();
    }
}
