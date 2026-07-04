using FluentAssertions;
using HomeSync.Api.Features.Diet;
using HomeSync.Api.Features.Diet.Services;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Moq;
using System.Linq.Expressions;

namespace HomeSync.Api.Tests.Features.Diet.Commands;

public class UpsertDietLogCommandHandlerTests
{
    private readonly Mock<IDietLogRepository> _repoMock = new();
    private readonly Mock<IUserContext> _contextMock = new();
    private readonly UpsertDietLogCommandHandler _sut;

    public UpsertDietLogCommandHandlerTests()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _sut = new UpsertDietLogCommandHandler(new DietLogWriter(_repoMock.Object, _contextMock.Object));
    }

    [Fact]
    public async Task Handle_SemRegistroExistente_ChamaCreateAsync()
    {
        _repoMock
            .Setup(r => r.FindOneAsync(It.IsAny<Expression<Func<DietLog, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((DietLog?)null);
        _repoMock
            .Setup(r => r.CreateAsync(It.IsAny<DietLog>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((DietLog d, CancellationToken ct) => d);

        var log = new DietLog { Date = new DateTime(2026, 6, 18) };
        await _sut.HandleAsync(new UpsertDietLogCommand(log));

        _repoMock.Verify(r => r.CreateAsync(It.IsAny<DietLog>(), It.IsAny<CancellationToken>()), Times.Once);
        _repoMock.Verify(r => r.Update(It.IsAny<string>(), It.IsAny<DietLog>()), Times.Never);
    }

    [Fact]
    public async Task Handle_ComRegistroExistente_ChamaUpdateAsyncComMesmoId()
    {
        var existing = new DietLog { Id = "log-existing", ProfileId = "profile-1" };
        _repoMock
            .Setup(r => r.FindOneAsync(It.IsAny<Expression<Func<DietLog, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing);
        _repoMock
            .Setup(r => r.Update(It.IsAny<string>(), It.IsAny<DietLog>()));

        var log = new DietLog { Date = new DateTime(2026, 6, 18) };
        var result = await _sut.HandleAsync(new UpsertDietLogCommand(log));

        _repoMock.Verify(r => r.Update("log-existing", log), Times.Once);
        result.Id.Should().Be("log-existing");
    }

    [Fact]
    public async Task Handle_NormalizaDataParaUTCStartOfDay()
    {
        _repoMock
            .Setup(r => r.FindOneAsync(It.IsAny<Expression<Func<DietLog, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((DietLog?)null);
        _repoMock
            .Setup(r => r.CreateAsync(It.IsAny<DietLog>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((DietLog d, CancellationToken ct) => d);

        var log = new DietLog { Date = new DateTime(2026, 6, 18, 14, 30, 0) };
        var result = await _sut.HandleAsync(new UpsertDietLogCommand(log));

        result.Date.Kind.Should().Be(DateTimeKind.Utc);
        result.Date.TimeOfDay.Should().Be(TimeSpan.Zero);
    }

    [Fact]
    public async Task Handle_DefineProfileIdDoContexto()
    {
        _repoMock
            .Setup(r => r.FindOneAsync(It.IsAny<Expression<Func<DietLog, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((DietLog?)null);
        _repoMock
            .Setup(r => r.CreateAsync(It.IsAny<DietLog>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((DietLog d, CancellationToken ct) => d);

        var log = new DietLog { Date = new DateTime(2026, 6, 18) };
        var result = await _sut.HandleAsync(new UpsertDietLogCommand(log));

        result.ProfileId.Should().Be("profile-1");
    }
}
