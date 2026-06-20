using HomeSync.Api.Features.Auth.Commands;
using FluentAssertions;
using HomeSync.Api.Features.Auth;
using HomeSync.Api.Helpers;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using HomeSync.Api.Services.Implementations;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using HomeSync.Api.Architecture.Security;
using HomeSync.Api.Architecture.CQRS;

namespace HomeSync.Api.Tests.Integration;

[Collection("Integration")]
public class AuthIntegrationTests
{
    private readonly IntegrationTestFixture _fixture;

    public AuthIntegrationTests(IntegrationTestFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task CreateUser_PersistsEmailNormalized()
    {
        await using var ctx = _fixture.CreateDbContext();
        var repo = new SqlRepository<User>(ctx);
        var mockSuperAdminPolicy = new Mock<ISuperAdminPolicy>();
        mockSuperAdminPolicy.Setup(x => x.IsSuperAdmin(It.IsAny<string>())).Returns(false);
        var mockMediator = new Mock<IMediatorBus>();

        var sut = new CreateUserCommandHandler(repo, mockSuperAdminPolicy.Object, mockMediator.Object);

        var result = await sut.HandleAsync(new CreateUserCommand("  Test@Example.COM  ", "Teste", "senha123", null));
        await ctx.SaveChangesAsync();

        result.Email.Should().Be("test@example.com");
        result.Id.Should().NotBeNullOrEmpty();
        result.CreatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));

        var persisted = await repo.GetByIdAsync(result.Id!);
        persisted.Should().NotBeNull();
        persisted!.Email.Should().Be("test@example.com");
    }

    [Fact]
    public async Task Authenticate_WithValidCredentials_ReturnsUser()
    {
        await using var ctx = _fixture.CreateDbContext();
        var repo = new SqlRepository<User>(ctx);

        var hash = PasswordHasher.HashPassword("minhasenha");
        await repo.CreateAsync(new User { Email = "auth@int.test", PasswordHash = hash, Name = "Auth User" });
        await ctx.SaveChangesAsync();

        IUserPermissionsCache cache = new UserPermissionsCache(
            new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions())),
            NullLogger<UserPermissionsCache>.Instance);
        var config = new ConfigurationBuilder().Build();
        var sut = new AuthenticateUserCommandHandler(repo, cache, config);

        var result = await sut.HandleAsync(new AuthenticateUserCommand("auth@int.test", "minhasenha"));
        await ctx.SaveChangesAsync();

        result.Should().NotBeNull();
        result!.Email.Should().Be("auth@int.test");
    }

    [Fact]
    public async Task Authenticate_WithWrongPassword_ReturnsNull()
    {
        await using var ctx = _fixture.CreateDbContext();
        var repo = new SqlRepository<User>(ctx);

        var hash = PasswordHasher.HashPassword("correta");
        await repo.CreateAsync(new User { Email = "wrong@int.test", PasswordHash = hash, Name = "Wrong User" });
        await ctx.SaveChangesAsync();

        IUserPermissionsCache cache = new UserPermissionsCache(
            new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions())),
            NullLogger<UserPermissionsCache>.Instance);
        var config = new ConfigurationBuilder().Build();
        var sut = new AuthenticateUserCommandHandler(repo, cache, config);

        var result = await sut.HandleAsync(new AuthenticateUserCommand("wrong@int.test", "errada"));

        result.Should().BeNull();
    }

    [Fact]
    public async Task CreateFamily_SetsCreatorAsFamilyAdminWithCode()
    {
        await using var ctx = _fixture.CreateDbContext();
        var userRepo = new SqlRepository<User>(ctx);
        var familyRepo = new SqlRepository<Family>(ctx);

        var creator = new User { Email = "creator@int.test", PasswordHash = "hash", Name = "Creator" };
        await userRepo.CreateAsync(creator);
        await ctx.SaveChangesAsync();

        var sut = new CreateFamilyCommandHandler(familyRepo, userRepo);
        var family = await sut.HandleAsync(new CreateFamilyCommand("Família Integração", creator.Id!));
        await ctx.SaveChangesAsync();

        family.Name.Should().Be("Família Integração");
        family.FamilyCode.Should().HaveLength(6);
        family.CreatorUserId.Should().Be(creator.Id);

        var updatedCreator = await userRepo.GetByIdAsync(creator.Id!);
        updatedCreator!.FamilyId.Should().Be(family.Id);
        updatedCreator.Role.Should().Be(Roles.FamilyAdmin);
        updatedCreator.AllowedTabs.Should().Contain(AllowedTabs.RemoveMember);
    }

    [Fact]
    public async Task RegisterLoginCreateFamily_E2EFlow()
    {
        await using var ctx = _fixture.CreateDbContext();
        var userRepo = new SqlRepository<User>(ctx);
        var familyRepo = new SqlRepository<Family>(ctx);

        // 1. Register
        var mockSuperAdminPolicy = new Mock<ISuperAdminPolicy>();
        mockSuperAdminPolicy.Setup(x => x.IsSuperAdmin(It.IsAny<string>())).Returns(false);
        var mockMediator = new Mock<IMediatorBus>();

        var createdUser = await new CreateUserCommandHandler(userRepo, mockSuperAdminPolicy.Object, mockMediator.Object)
            .HandleAsync(new CreateUserCommand("e2e@int.test", "E2E User", "senha_e2e", null));
        await ctx.SaveChangesAsync();

        createdUser.Id.Should().NotBeNullOrEmpty();
        createdUser.Email.Should().Be("e2e@int.test");

        // 2. Login
        IUserPermissionsCache cache = new UserPermissionsCache(
            new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions())),
            NullLogger<UserPermissionsCache>.Instance);
        var config = new ConfigurationBuilder().Build();
        var authenticated = await new AuthenticateUserCommandHandler(userRepo, cache, config)
            .HandleAsync(new AuthenticateUserCommand("e2e@int.test", "senha_e2e"));
        await ctx.SaveChangesAsync();
        authenticated.Should().NotBeNull();

        // 3. Create Family
        var family = await new CreateFamilyCommandHandler(familyRepo, userRepo)
            .HandleAsync(new CreateFamilyCommand("Família E2E", createdUser.Id!));
        await ctx.SaveChangesAsync();
        family.Name.Should().Be("Família E2E");
        family.FamilyCode.Should().HaveLength(6);

        // 4. Verify creator is FamilyAdmin
        var finalUser = await userRepo.GetByIdAsync(createdUser.Id!);
        finalUser!.FamilyId.Should().Be(family.Id);
        finalUser.Role.Should().Be(Roles.FamilyAdmin);
    }
}
