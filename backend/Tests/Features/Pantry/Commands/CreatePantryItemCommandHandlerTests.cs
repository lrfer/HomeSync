using FluentAssertions;
using HomeSync.Api.Features.Pantry;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Moq;

namespace HomeSync.Api.Tests.Features.Pantry.Commands;

public class CreatePantryItemCommandHandlerTests
{
    private readonly Mock<IRepository<PantryItem>> _repoMock = new();
    private readonly Mock<IUserContext> _contextMock = new();
    private readonly CreatePantryItemCommandHandler _sut;

    public CreatePantryItemCommandHandlerTests()
    {
        _repoMock
            .Setup(r => r.CreateAsync(It.IsAny<PantryItem>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((PantryItem p, CancellationToken ct) => p);

        _sut = new CreatePantryItemCommandHandler(_repoMock.Object, _contextMock.Object);
    }

    [Fact]
    public async Task Handle_DefineProfileIdDoContexto()
    {
        var profileId = "profile-123";
        _contextMock.Setup(c => c.ActiveProfileId).Returns(profileId);

        var item = new PantryItem { Name = "Farinha", Quantity = 500, Unit = "g" };
        var result = await _sut.HandleAsync(new CreatePantryItemCommand(item));

        result.ProfileId.Should().Be(profileId);
    }

    [Fact]
    public async Task Handle_DefineCreatedAtEUpdatedAt_ComoUtcNow()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-123");

        var antes = DateTime.UtcNow;
        var item = new PantryItem { Name = "Feijão", Quantity = 1000, Unit = "g" };
        var result = await _sut.HandleAsync(new CreatePantryItemCommand(item));
        var depois = DateTime.UtcNow;

        result.CreatedAt.Should().BeOnOrAfter(antes).And.BeOnOrBefore(depois);
        result.UpdatedAt.Should().BeOnOrAfter(antes).And.BeOnOrBefore(depois);
    }

    [Fact]
    public async Task Handle_ChamaRepositorioCreateAsync_UmaVez()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-123");

        await _sut.HandleAsync(new CreatePantryItemCommand(new PantryItem { Name = "Macarrão" }));

        _repoMock.Verify(r => r.CreateAsync(It.IsAny<PantryItem>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_RetornaOMesmoItem()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-123");

        var item = new PantryItem { Name = "Azeite" };
        var result = await _sut.HandleAsync(new CreatePantryItemCommand(item));

        result.Should().BeSameAs(item);
    }
}
