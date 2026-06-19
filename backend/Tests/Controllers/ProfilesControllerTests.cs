using HomeSync.Api.Features.Auth.Commands;
using FluentAssertions;
using HomeSync.Api.Controllers;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Features.Auth;
using HomeSync.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace HomeSync.Api.Tests.Controllers;

public class ProfilesControllerTests : ControllerTestBase
{
    private readonly ProfilesController _sut;

    public ProfilesControllerTests()
    {
        _sut = new ProfilesController(MediatorMock.Object);
        SetupControllerContext(_sut);
    }

    // ──── GetAll ────

    [Fact]
    public async Task GetAll_RetornaListaMapeada_Retorna200()
    {
        var profiles = new List<UserProfile>
        {
            new() { Id = "pf1", Name = "João", OwnerId = "u1" },
            new() { Id = "pf2", Name = "Maria", OwnerId = "u1" }
        };
        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetAllProfilesQuery>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(profiles);

        var result = await _sut.GetAll();

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        var dtos = ok.Value.Should().BeOfType<List<UserProfileDto>>().Subject;
        dtos.Should().HaveCount(2);
        dtos[0].Name.Should().Be("João");
    }

    // ──── GetById ────

    [Fact]
    public async Task GetById_PerfilEncontrado_Retorna200()
    {
        var profile = new UserProfile { Id = "pf1", Name = "João", OwnerId = "u1" };
        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetProfileByIdQuery>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(profile);

        var result = await _sut.GetById("pf1");

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().BeOfType<UserProfileDto>().Which.Name.Should().Be("João");
    }

    [Fact]
    public async Task GetById_PerfilNaoEncontrado_LancaNotFoundException()
    {
        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetProfileByIdQuery>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync((UserProfile?)null);

        var act = async () => await _sut.GetById("nao-existe");

        await act.Should().ThrowAsync<Exceptions.NotFoundException>();
    }

    // ──── Create ────

    [Fact]
    public async Task Create_PerfilValido_Retorna201()
    {
        var created = new UserProfile { Id = "pf-novo", Name = "Pedro", OwnerId = "u1" };
        MediatorMock.Setup(m => m.SendAsync(It.IsAny<CreateProfileCommand>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(created);

        var result = await _sut.Create(new UserProfileDto { Name = "Pedro" });

        var createdAt = result.Result.Should().BeOfType<CreatedAtActionResult>().Subject;
        createdAt.StatusCode.Should().Be(201);
        createdAt.Value.Should().BeOfType<UserProfileDto>().Which.Name.Should().Be("Pedro");
    }

    // ──── Update ────

    [Fact]
    public async Task Update_PerfilEncontrado_Retorna204()
    {
        var existing = new UserProfile { Id = "pf1", Name = "João", OwnerId = "u1" };
        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetProfileByIdQuery>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(existing);
        MediatorMock.Setup(m => m.SendAsync(It.IsAny<UpdateProfileCommand>(), It.IsAny<CancellationToken>()))
                    .Returns(Task.CompletedTask);

        var result = await _sut.Update("pf1", new UserProfileDto { Name = "João Atualizado" });

        result.Should().BeOfType<NoContentResult>();
    }

    [Fact]
    public async Task Update_PerfilNaoEncontrado_LancaNotFoundException()
    {
        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetProfileByIdQuery>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync((UserProfile?)null);

        var act = async () => await _sut.Update("nao-existe", new UserProfileDto());

        await act.Should().ThrowAsync<Exceptions.NotFoundException>();
    }

    // ──── Delete ────

    [Fact]
    public async Task Delete_PerfilEncontrado_Retorna204()
    {
        var existing = new UserProfile { Id = "pf1", Name = "João", OwnerId = "u1" };
        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetProfileByIdQuery>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(existing);
        MediatorMock.Setup(m => m.SendAsync(It.IsAny<DeleteProfileCommand>(), It.IsAny<CancellationToken>()))
                    .Returns(Task.CompletedTask);

        var result = await _sut.Delete("pf1");

        result.Should().BeOfType<NoContentResult>();
    }

    [Fact]
    public async Task Delete_PerfilNaoEncontrado_LancaNotFoundException()
    {
        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetProfileByIdQuery>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync((UserProfile?)null);

        var act = async () => await _sut.Delete("nao-existe");

        await act.Should().ThrowAsync<Exceptions.NotFoundException>();
    }
}
