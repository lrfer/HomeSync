using HomeSync.Api.Features.Pantry;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using Moq;

namespace HomeSync.Api.Tests.Features.Pantry.Commands;

public class DeletePantryItemCommandHandlerTests
{
    private readonly Mock<IRepository<PantryItem>> _repoMock = new();
    private readonly DeletePantryItemCommandHandler _sut;

    public DeletePantryItemCommandHandlerTests()
    {
        _repoMock
            .Setup(r => r.DeleteAsync(It.IsAny<string>()))
            .Returns(Task.CompletedTask);
        _sut = new DeletePantryItemCommandHandler(_repoMock.Object);
    }

    [Fact]
    public async Task Handle_ChamaDeleteAsyncComIdCorreto()
    {
        await _sut.HandleAsync(new DeletePantryItemCommand("item-123"));

        _repoMock.Verify(r => r.DeleteAsync("item-123"), Times.Once);
    }

    [Fact]
    public async Task Handle_NaoChamaDeleteParaOutrosIds()
    {
        await _sut.HandleAsync(new DeletePantryItemCommand("item-abc"));

        _repoMock.Verify(r => r.DeleteAsync("item-abc"), Times.Once);
        _repoMock.Verify(r => r.DeleteAsync("item-outro"), Times.Never);
    }
}
