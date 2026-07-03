using FluentAssertions;
using HomeSync.Api.Features.Diet;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Moq;
using System.Linq.Expressions;

namespace HomeSync.Api.Tests.Features.Diet.Queries;

public class GetDietLogsByRangeQueryHandlerTests
{
    private readonly Mock<IDietLogRepository> _repoMock = new();
    private readonly Mock<IUserContext> _contextMock = new();
    private readonly GetDietLogsByRangeQueryHandler _sut;

    public GetDietLogsByRangeQueryHandlerTests()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _sut = new GetDietLogsByRangeQueryHandler(_repoMock.Object, _contextMock.Object);
    }

    [Fact]
    public async Task Handle_ComLogsNoIntervalo_RetornaOrdenadoPorData()
    {
        var from = new DateTime(2026, 6, 1);
        var to = new DateTime(2026, 6, 7);
        var logs = new List<DietLog>
        {
            new() { Id = "log-3", Date = new DateTime(2026, 6, 3), ProfileId = "profile-1" },
            new() { Id = "log-1", Date = new DateTime(2026, 6, 1), ProfileId = "profile-1" },
            new() { Id = "log-2", Date = new DateTime(2026, 6, 2), ProfileId = "profile-1" },
        };
        _repoMock
            .Setup(r => r.FindReadOnlyAsync(It.IsAny<ISpecification<DietLog>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<DietLog> { logs[1], logs[2], logs[0] });

        var result = await _sut.HandleAsync(new GetDietLogsByRangeQuery(from, to));

        result.Should().HaveCount(3);
        result[0].Id.Should().Be("log-1");
        result[1].Id.Should().Be("log-2");
        result[2].Id.Should().Be("log-3");
    }

    [Fact]
    public async Task Handle_SemLogsNoIntervalo_RetornaListaVazia()
    {
        _repoMock
            .Setup(r => r.FindReadOnlyAsync(It.IsAny<ISpecification<DietLog>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<DietLog>());

        var result = await _sut.HandleAsync(new GetDietLogsByRangeQuery(
            new DateTime(2026, 6, 1), new DateTime(2026, 6, 7)));

        result.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_ChamaFindAsyncUmaVez()
    {
        _repoMock
            .Setup(r => r.FindReadOnlyAsync(It.IsAny<ISpecification<DietLog>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<DietLog>());

        await _sut.HandleAsync(new GetDietLogsByRangeQuery(DateTime.UtcNow, DateTime.UtcNow.AddDays(7)));

        _repoMock.Verify(r => r.FindReadOnlyAsync(It.IsAny<ISpecification<DietLog>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_IntervaloDe1Dia_RetornaLogDodia()
    {
        var dia = new DateTime(2026, 6, 15);
        var log = new DietLog { Id = "log-15", Date = dia, ProfileId = "profile-1" };
        _repoMock
            .Setup(r => r.FindReadOnlyAsync(It.IsAny<ISpecification<DietLog>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<DietLog> { log });

        var result = await _sut.HandleAsync(new GetDietLogsByRangeQuery(dia, dia));

        result.Should().ContainSingle(l => l.Id == "log-15");
    }
}
