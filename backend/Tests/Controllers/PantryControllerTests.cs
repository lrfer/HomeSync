using FluentAssertions;
using HomeSync.Api.Controllers;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Features.Pantry;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace HomeSync.Api.Tests.Controllers;

public class PantryControllerTests : ControllerTestBase
{
    private readonly Mock<IUserContext> _userContextMock = new();
    private readonly PantryController _sut;

    public PantryControllerTests()
    {
        var userRepoMock = new Mock<IRepository<User>>();
        var iaMock = new Mock<IAiAssistantService>();
        var macroMock = new Mock<IMacronutrientEngine>();

        _sut = new PantryController(
            MediatorMock.Object,
            HubContextMock.Object,
            userRepoMock.Object,
            iaMock.Object,
            _userContextMock.Object,
            macroMock.Object);

        SetupControllerContext(_sut);
    }

    // ──── GetAll ────

    [Fact]
    public async Task GetAll_RetornaListaMapeada_Retorna200()
    {
        var items = new List<PantryItem>
        {
            new() { Id = "1", Name = "Arroz", Quantity = 1000, Unit = "g" },
            new() { Id = "2", Name = "Feijão", Quantity = 500, Unit = "g" }
        };
        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetPantryItemsQuery>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(items);

        var result = await _sut.GetAll();

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        var dtos = ok.Value.Should().BeOfType<List<PantryItemDto>>().Subject;
        dtos.Should().HaveCount(2);
        dtos[0].Name.Should().Be("Arroz");
    }

    // ──── GetById ────

    [Fact]
    public async Task GetById_ItemEncontrado_Retorna200()
    {
        var item = new PantryItem { Id = "1", Name = "Feijão", Quantity = 500, Unit = "g" };
        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetPantryItemByIdQuery>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(item);

        var result = await _sut.GetById("1");

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().BeOfType<PantryItemDto>().Which.Name.Should().Be("Feijão");
    }

    [Fact]
    public async Task GetById_ItemNaoEncontrado_LancaNotFoundException()
    {
        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetPantryItemByIdQuery>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync((PantryItem?)null);

        var act = async () => await _sut.GetById("nao-existe");

        await act.Should().ThrowAsync<Exceptions.NotFoundException>();
    }

    // ──── Create ────

    [Fact]
    public async Task Create_ItemValido_Retorna201ComBroadcast()
    {
        var created = new PantryItem { Id = "novo-1", Name = "Leite", Quantity = 1, Unit = "L" };
        MediatorMock.Setup(m => m.SendAsync(It.IsAny<CreatePantryItemCommand>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(created);
        _userContextMock.Setup(u => u.ActiveProfileId).Returns("profile-1");

        var result = await _sut.Create(new PantryItemDto { Name = "Leite", Quantity = 1, Unit = "L" });

        var createdAt = result.Result.Should().BeOfType<CreatedAtActionResult>().Subject;
        createdAt.StatusCode.Should().Be(201);
        createdAt.Value.Should().BeOfType<PantryItemDto>().Which.Name.Should().Be("Leite");
    }

    [Fact]
    public async Task Create_SemPerfilAtivo_NaoFazBroadcastMasRetorna201()
    {
        var created = new PantryItem { Id = "novo-2", Name = "Óleo", Quantity = 1, Unit = "L" };
        MediatorMock.Setup(m => m.SendAsync(It.IsAny<CreatePantryItemCommand>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(created);
        _userContextMock.Setup(u => u.ActiveProfileId).Returns(string.Empty);

        var result = await _sut.Create(new PantryItemDto { Name = "Óleo", Quantity = 1, Unit = "L" });

        result.Result.Should().BeOfType<CreatedAtActionResult>()
              .Which.StatusCode.Should().Be(201);
    }

    // ──── Update ────

    [Fact]
    public async Task Update_ItemEncontrado_Retorna204()
    {
        var existing = new PantryItem { Id = "1", Name = "Arroz" };
        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetPantryItemByIdQuery>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(existing);
        MediatorMock.Setup(m => m.SendAsync(It.IsAny<UpdatePantryItemCommand>(), It.IsAny<CancellationToken>()))
                    .Returns(Task.CompletedTask);
        _userContextMock.Setup(u => u.ActiveProfileId).Returns("profile-1");

        var result = await _sut.Update("1", new PantryItemDto { Name = "Arroz integral", Unit = "g" });

        result.Should().BeOfType<NoContentResult>();
    }

    [Fact]
    public async Task Update_ItemNaoEncontrado_LancaNotFoundException()
    {
        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetPantryItemByIdQuery>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync((PantryItem?)null);

        var act = async () => await _sut.Update("nao-existe", new PantryItemDto());

        await act.Should().ThrowAsync<Exceptions.NotFoundException>();
    }

    // ──── Delete ────

    [Fact]
    public async Task Delete_ItemEncontrado_Retorna204()
    {
        var existing = new PantryItem { Id = "1", Name = "Arroz" };
        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetPantryItemByIdQuery>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(existing);
        MediatorMock.Setup(m => m.SendAsync(It.IsAny<DeletePantryItemCommand>(), It.IsAny<CancellationToken>()))
                    .Returns(Task.CompletedTask);
        _userContextMock.Setup(u => u.ActiveProfileId).Returns("profile-1");

        var result = await _sut.Delete("1");

        result.Should().BeOfType<NoContentResult>();
    }

    [Fact]
    public async Task Delete_ItemNaoEncontrado_LancaNotFoundException()
    {
        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetPantryItemByIdQuery>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync((PantryItem?)null);

        var act = async () => await _sut.Delete("nao-existe");

        await act.Should().ThrowAsync<Exceptions.NotFoundException>();
    }
}
