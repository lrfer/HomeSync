using HomeSync.Api.Features.Recipes;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using Moq;

namespace HomeSync.Api.Tests.Features.Recipes.Commands;

public class DeleteRecipeCommandHandlerTests
{
    private readonly Mock<IRecipeRepository> _repoMock = new();
    private readonly DeleteRecipeCommandHandler _sut;

    public DeleteRecipeCommandHandlerTests()
    {
        _repoMock
            .Setup(r => r.DeleteAsync(It.IsAny<string>()))
            .Returns(Task.CompletedTask);
        _sut = new DeleteRecipeCommandHandler(_repoMock.Object);
    }

    [Fact]
    public async Task Handle_ChamaDeleteAsyncComIdCorreto()
    {
        await _sut.HandleAsync(new DeleteRecipeCommand("recipe-xyz"));

        _repoMock.Verify(r => r.DeleteAsync("recipe-xyz"), Times.Once);
    }

    [Fact]
    public async Task Handle_NaoChamaDeleteParaOutrosIds()
    {
        await _sut.HandleAsync(new DeleteRecipeCommand("recipe-abc"));

        _repoMock.Verify(r => r.DeleteAsync("recipe-abc"), Times.Once);
        _repoMock.Verify(r => r.DeleteAsync("recipe-outro"), Times.Never);
    }
}
