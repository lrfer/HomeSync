using FluentAssertions;
using HomeSync.Api.Features.Diet;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Moq;
using System.Linq.Expressions;

namespace HomeSync.Api.Tests.Features.Diet.Queries;

public class GetDietLogByDateQueryHandlerTests
{
    private readonly Mock<IDietLogRepository> _repoMock = new();
    private readonly Mock<IUserContext> _contextMock = new();
    private readonly GetDietLogByDateQueryHandler _sut;

    public GetDietLogByDateQueryHandlerTests()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _sut = new GetDietLogByDateQueryHandler(_repoMock.Object, _contextMock.Object);
    }

    [Fact]
    public async Task Handle_EncontraLog_RetornaLog()
    {
        var date = new DateTime(2026, 6, 18);
        var log = new DietLog { Id = "log-1", Date = date, ProfileId = "profile-1" };
        _repoMock
            .Setup(r => r.FindOneAsync(It.IsAny<Expression<Func<DietLog, bool>>>()))
            .ReturnsAsync(log);

        var result = await _sut.HandleAsync(new GetDietLogByDateQuery(date));

        result.Should().NotBeNull();
        result!.Id.Should().Be("log-1");
    }

    [Fact]
    public async Task Handle_NaoEncontrado_RetornaNull()
    {
        _repoMock
            .Setup(r => r.FindOneAsync(It.IsAny<Expression<Func<DietLog, bool>>>()))
            .ReturnsAsync((DietLog?)null);

        var result = await _sut.HandleAsync(new GetDietLogByDateQuery(new DateTime(2026, 6, 18)));

        result.Should().BeNull();
    }

    [Fact]
    public async Task Handle_ChamaFindOneAsyncUmaVez()
    {
        _repoMock
            .Setup(r => r.FindOneAsync(It.IsAny<Expression<Func<DietLog, bool>>>()))
            .ReturnsAsync((DietLog?)null);

        await _sut.HandleAsync(new GetDietLogByDateQuery(DateTime.UtcNow));

        _repoMock.Verify(r => r.FindOneAsync(It.IsAny<Expression<Func<DietLog, bool>>>()), Times.Once);
    }
}
