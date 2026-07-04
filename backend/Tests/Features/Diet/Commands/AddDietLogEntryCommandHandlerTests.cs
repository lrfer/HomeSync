using FluentAssertions;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Features.Diet;
using HomeSync.Api.Features.Diet.Services;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Moq;
using System;
using System.Linq.Expressions;

namespace HomeSync.Api.Tests.Features.Diet.Commands;

public class AddDietLogEntryCommandHandlerTests
{
    private readonly Mock<IMediatorBus> _mediatorMock = new();
    private readonly Mock<IDietLogRepository> _repoMock = new();
    private readonly Mock<IUserContext> _contextMock = new();
    private readonly AddDietLogEntryCommandHandler _sut;

    public AddDietLogEntryCommandHandlerTests()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        // R17-B4: o handler agora grava direto pelo IDietLogWriter (mesmo escopo/UoW),
        // não mais despachando UpsertDietLogCommand pelo bus. Usamos o writer real sobre
        // um repositório mockado para exercitar o caminho de persistência de ponta a ponta.
        _repoMock
            .Setup(r => r.FindOneAsync(It.IsAny<Expression<Func<DietLog, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((DietLog?)null);
        _repoMock
            .Setup(r => r.CreateAsync(It.IsAny<DietLog>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((DietLog d, CancellationToken _) => d);

        var writer = new DietLogWriter(_repoMock.Object, _contextMock.Object);
        _sut = new AddDietLogEntryCommandHandler(_mediatorMock.Object, writer);
    }

    [Fact]
    public async Task Handle_LogExistente_AdicionaEntryAoLogExistente()
    {
        var existingLog = new DietLog { Id = "log-1", Date = new DateTime(2026, 6, 18), ProfileId = "profile-1" };
        _mediatorMock
            .Setup(m => m.QueryAsync(It.IsAny<GetDietLogByDateQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingLog);
        var entry = new DietEntry { Title = "Frango", Quantity = 150, Unit = "g" };

        var result = await _sut.HandleAsync(new AddDietLogEntryCommand(new DateTime(2026, 6, 18), entry));

        result.Entries.Should().ContainSingle(e => e.Title == "Frango");
        result.Id.Should().Be("log-1");
    }

    [Fact]
    public async Task Handle_SemLogExistente_CriaNovoLog()
    {
        _mediatorMock
            .Setup(m => m.QueryAsync(It.IsAny<GetDietLogByDateQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((DietLog?)null);
        var entry = new DietEntry { Title = "Arroz", Quantity = 100, Unit = "g" };

        var result = await _sut.HandleAsync(new AddDietLogEntryCommand(new DateTime(2026, 6, 18), entry));

        result.Should().NotBeNull();
        result.Entries.Should().ContainSingle(e => e.Title == "Arroz");
    }

    [Fact]
    public async Task Handle_SemLogExistente_DefineProfileIdNoNovoLog()
    {
        _mediatorMock
            .Setup(m => m.QueryAsync(It.IsAny<GetDietLogByDateQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((DietLog?)null);
        var entry = new DietEntry { Title = "Feijão", Quantity = 80, Unit = "g" };

        var result = await _sut.HandleAsync(new AddDietLogEntryCommand(new DateTime(2026, 6, 18), entry));

        result.ProfileId.Should().Be("profile-1");
    }

    [Fact]
    public async Task Handle_SemLogExistente_NormalizaDataParaUtcStartOfDay()
    {
        _mediatorMock
            .Setup(m => m.QueryAsync(It.IsAny<GetDietLogByDateQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((DietLog?)null);
        var entry = new DietEntry { Title = "Ovo", Quantity = 50, Unit = "g" };

        var result = await _sut.HandleAsync(new AddDietLogEntryCommand(new DateTime(2026, 6, 18, 14, 30, 0), entry));

        result.Date.Kind.Should().Be(DateTimeKind.Utc);
        result.Date.TimeOfDay.Should().Be(TimeSpan.Zero);
    }

    [Fact]
    public async Task Handle_SemLogExistente_PersisteODiarioUmaVez()
    {
        // R17-B4: garante que a gravação ocorre pelo writer (repo) e NÃO por um comando
        // aninhado no bus — nenhum UpsertDietLogCommand deve ser despachado.
        _mediatorMock
            .Setup(m => m.QueryAsync(It.IsAny<GetDietLogByDateQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((DietLog?)null);
        var entry = new DietEntry { Title = "Banana", Quantity = 120, Unit = "g" };

        await _sut.HandleAsync(new AddDietLogEntryCommand(new DateTime(2026, 6, 18), entry));

        _repoMock.Verify(r => r.CreateAsync(It.IsAny<DietLog>(), It.IsAny<CancellationToken>()), Times.Once);
        _mediatorMock.Verify(m => m.SendAsync(It.IsAny<UpsertDietLogCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
