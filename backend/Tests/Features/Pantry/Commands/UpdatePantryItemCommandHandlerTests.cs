using FluentAssertions;
using HomeSync.Api.Features.Pantry;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Moq;

namespace HomeSync.Api.Tests.Features.Pantry.Commands;

public class UpdatePantryItemCommandHandlerTests
{
    private readonly Mock<IRepository<PantryItem>> _repoMock = new();
    private readonly Mock<IUserContext> _contextMock = new();
    private readonly UpdatePantryItemCommandHandler _sut;

    public UpdatePantryItemCommandHandlerTests()
    {
        _repoMock
            .Setup(r => r.UpdateAsync(It.IsAny<string>(), It.IsAny<PantryItem>()))
            .Returns(Task.CompletedTask);
        _sut = new UpdatePantryItemCommandHandler(_repoMock.Object, _contextMock.Object);
    }

    [Fact]
    public async Task Handle_DefineProfileIdDoContexto()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-42");
        var item = new PantryItem { Name = "Sal" };

        await _sut.HandleAsync(new UpdatePantryItemCommand("item-1", item));

        item.ProfileId.Should().Be("profile-42");
    }

    [Fact]
    public async Task Handle_DefineUpdatedAtComoUtcNow()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        var item = new PantryItem { Name = "Feijão" };
        var antes = DateTime.UtcNow;

        await _sut.HandleAsync(new UpdatePantryItemCommand("item-1", item));

        item.UpdatedAt.Should().BeOnOrAfter(antes).And.BeOnOrBefore(DateTime.UtcNow);
    }

    [Fact]
    public async Task Handle_ChamaUpdateAsyncComIdCorreto()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        var item = new PantryItem { Name = "Óleo" };

        await _sut.HandleAsync(new UpdatePantryItemCommand("item-xyz", item));

        _repoMock.Verify(r => r.UpdateAsync("item-xyz", item), Times.Once);
    }
}
