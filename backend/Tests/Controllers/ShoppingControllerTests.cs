using FluentAssertions;
using HomeSync.Api.Controllers;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Features.Shopping;
using HomeSync.Api.Models;
using HomeSync.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace HomeSync.Api.Tests.Controllers;

public class ShoppingControllerTests : ControllerTestBase
{
    private readonly Mock<IUserContext> _userContextMock = new();
    private readonly ShoppingController _sut;

    public ShoppingControllerTests()
    {
        var iaMock = new Mock<IAiAssistantService>();
        var ocrMock = new Mock<IOcrSanitizerService>();

        _sut = new ShoppingController(
            MediatorMock.Object,
            HubContextMock.Object,
            iaMock.Object,
            _userContextMock.Object,
            ocrMock.Object);

        SetupControllerContext(_sut);
    }

    // ──── GetAll ────

    [Fact]
    public async Task GetAll_RetornaListaMapeada_Retorna200()
    {
        var items = new List<ShoppingItem>
        {
            new() { Id = "s1", Name = "Leite", Quantity = 2, Unit = "L" },
            new() { Id = "s2", Name = "Pão", Quantity = 1, Unit = "un" }
        };
        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetShoppingItemsQuery>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(items);

        var result = await _sut.GetAll();

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        var dtos = ok.Value.Should().BeOfType<List<ShoppingItemDto>>().Subject;
        dtos.Should().HaveCount(2);
        dtos[0].Name.Should().Be("Leite");
    }

    // ──── Create ────

    [Fact]
    public async Task Create_ItemValido_Retorna201ComBroadcast()
    {
        var created = new ShoppingItem { Id = "novo-s1", Name = "Manteiga", Quantity = 1, Unit = "un" };
        MediatorMock.Setup(m => m.SendAsync(It.IsAny<CreateShoppingItemCommand>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(created);
        _userContextMock.Setup(u => u.ActiveProfileId).Returns("profile-1");

        var result = await _sut.Create(new ShoppingItemDto { Name = "Manteiga", Quantity = 1, Unit = "un" });

        var createdAt = result.Result.Should().BeOfType<CreatedAtActionResult>().Subject;
        createdAt.StatusCode.Should().Be(201);
        createdAt.Value.Should().BeOfType<ShoppingItemDto>().Which.Name.Should().Be("Manteiga");
    }

    // ──── Update ────

    [Fact]
    public async Task Update_ItemEncontrado_Retorna204()
    {
        var existing = new ShoppingItem { Id = "s1", Name = "Leite" };
        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetShoppingItemByIdQuery>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(existing);
        MediatorMock.Setup(m => m.SendAsync(It.IsAny<UpdateShoppingItemCommand>(), It.IsAny<CancellationToken>()))
                    .Returns(Task.CompletedTask);
        _userContextMock.Setup(u => u.ActiveProfileId).Returns("profile-1");

        var result = await _sut.Update("s1", new ShoppingItemDto { Name = "Leite desnatado", Unit = "L", IsChecked = true });

        result.Should().BeOfType<NoContentResult>();
    }

    [Fact]
    public async Task Update_ItemNaoEncontrado_LancaNotFoundException()
    {
        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetShoppingItemByIdQuery>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync((ShoppingItem?)null);

        var act = async () => await _sut.Update("nao-existe", new ShoppingItemDto());

        await act.Should().ThrowAsync<Exceptions.NotFoundException>();
    }

    // ──── Delete ────

    [Fact]
    public async Task Delete_ItemEncontrado_Retorna204()
    {
        var existing = new ShoppingItem { Id = "s1", Name = "Leite" };
        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetShoppingItemByIdQuery>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(existing);
        MediatorMock.Setup(m => m.SendAsync(It.IsAny<DeleteShoppingItemCommand>(), It.IsAny<CancellationToken>()))
                    .Returns(Task.CompletedTask);
        _userContextMock.Setup(u => u.ActiveProfileId).Returns("profile-1");

        var result = await _sut.Delete("s1");

        result.Should().BeOfType<NoContentResult>();
    }

    [Fact]
    public async Task Delete_ItemNaoEncontrado_LancaNotFoundException()
    {
        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetShoppingItemByIdQuery>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync((ShoppingItem?)null);

        var act = async () => await _sut.Delete("nao-existe");

        await act.Should().ThrowAsync<Exceptions.NotFoundException>();
    }

    // ──── ClearCompleted ────

    [Fact]
    public async Task ClearCompleted_Retorna204()
    {
        MediatorMock.Setup(m => m.SendAsync(It.IsAny<ClearCompletedShoppingItemsCommand>(), It.IsAny<CancellationToken>()))
                    .Returns(Task.CompletedTask);
        _userContextMock.Setup(u => u.ActiveProfileId).Returns("profile-1");

        var result = await _sut.ClearCompleted();

        result.Should().BeOfType<NoContentResult>();
    }

    // ──── GetFamilyLogs ────

    [Fact]
    public async Task GetFamilyLogs_RepassaLogsDaQuery_SemReTruncar()
    {
        // R19-C5: o limite de 50 vive na GetFamilyAuditLogsQuery (Take(50) no banco);
        // o controller apenas repassa — o Take duplicado foi removido.
        var logs = new List<FamilyAuditLog>();
        for (int i = 0; i < 50; i++)
        {
            logs.Add(new FamilyAuditLog { Action = $"A{i}", CreatedAt = DateTime.UtcNow.AddMinutes(-i) });
        }

        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetFamilyAuditLogsQuery>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(logs);

        var result = await _sut.GetFamilyLogs("fam1");

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        var returnedLogs = ok.Value.Should().BeAssignableTo<IEnumerable<FamilyAuditLog>>().Subject;
        returnedLogs.Should().BeSameAs(logs);
    }
}
