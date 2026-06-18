using FluentAssertions;
using HomeSync.Api.Features.Diet;
using HomeSync.Api.Repositories;
using Moq;

namespace HomeSync.Api.Tests.Features.Diet.Commands;

public class DeleteDietLogCommandHandlerTests
{
    private readonly Mock<IDietLogRepository> _repoMock = new();
    private readonly DeleteDietLogCommandHandler _sut;

    public DeleteDietLogCommandHandlerTests()
    {
        _sut = new DeleteDietLogCommandHandler(_repoMock.Object);
    }

    [Fact]
    public async Task Handle_ChamaDeleteAsyncComIdCorreto()
    {
        await _sut.HandleAsync(new DeleteDietLogCommand("log-abc"));

        _repoMock.Verify(r => r.DeleteAsync("log-abc"), Times.Once);
    }

    [Fact]
    public async Task Handle_NaoChamaOutrosMetodosDoRepositorio()
    {
        await _sut.HandleAsync(new DeleteDietLogCommand("log-xyz"));

        _repoMock.Verify(r => r.GetAllAsync(), Times.Never);
        _repoMock.Verify(r => r.CreateAsync(It.IsAny<HomeSync.Api.Models.DietLog>()), Times.Never);
        _repoMock.Verify(r => r.UpdateAsync(It.IsAny<string>(), It.IsAny<HomeSync.Api.Models.DietLog>()), Times.Never);
    }
}
