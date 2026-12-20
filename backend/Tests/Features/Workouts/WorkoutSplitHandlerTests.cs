using System.Linq.Expressions;
using FluentAssertions;
using HomeSync.Api.Exceptions;
using HomeSync.Api.Features.Workouts;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Moq;

namespace HomeSync.Api.Tests.Features.Workouts;

public class WorkoutSplitHandlerTests
{
    private readonly Mock<IRepository<WorkoutSplit>> _repoMock = new();
    private readonly Mock<IUserContext> _contextMock = new();

    public WorkoutSplitHandlerTests()
    {
        _contextMock.Setup(c => c.UserId).Returns("user-1");
        _repoMock
            .Setup(r => r.CreateAsync(It.IsAny<WorkoutSplit>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((WorkoutSplit s, CancellationToken _) => s);
    }

    private void SetupSplitsDoUsuario(params WorkoutSplit[] splits)
    {
        _repoMock
            .Setup(r => r.FindAsync(It.IsAny<Expression<Func<WorkoutSplit, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(splits.ToList());
    }

    private static WorkoutSplit Split(string id, int position) =>
        new() { Id = id, ProfileId = "user-1", Title = id, Position = position };

    // ──── Create ────

    [Fact]
    public async Task Create_EntraNoTopoEEmpurraAsDemais()
    {
        var a = Split("a", 0);
        var b = Split("b", 1);
        SetupSplitsDoUsuario(a, b);
        var sut = new CreateWorkoutSplitCommandHandler(_repoMock.Object, _contextMock.Object);

        var created = await sut.HandleAsync(new CreateWorkoutSplitCommand(new WorkoutSplit { Title = "PPL" }));

        created.Position.Should().Be(0);
        a.Position.Should().Be(1);
        b.Position.Should().Be(2);
        _repoMock.Verify(r => r.Update("a", a), Times.Once);
        _repoMock.Verify(r => r.Update("b", b), Times.Once);
    }

    [Fact]
    public async Task Create_ForcaDonoEIgnoraIdDoCliente()
    {
        SetupSplitsDoUsuario();
        var sut = new CreateWorkoutSplitCommandHandler(_repoMock.Object, _contextMock.Object);

        var created = await sut.HandleAsync(new CreateWorkoutSplitCommand(
            new WorkoutSplit { Id = "forjado", ProfileId = "outro-user", Title = "PPL", Position = 7 }));

        created.Id.Should().BeNull("o repositório gera o id");
        created.ProfileId.Should().Be("user-1");
        created.Position.Should().Be(0);
    }

    [Fact]
    public async Task Create_GeraIdsDeRotinaFaltantesEDuplicados()
    {
        SetupSplitsDoUsuario();
        var sut = new CreateWorkoutSplitCommandHandler(_repoMock.Object, _contextMock.Object);
        var split = new WorkoutSplit
        {
            Title = "ABC",
            Routines =
            {
                new WorkoutRoutine { Id = "", Title = "A" },
                new WorkoutRoutine { Id = "x", Title = "B" },
                new WorkoutRoutine { Id = "x", Title = "C" } // copiado de B, id incluso
            }
        };

        var created = await sut.HandleAsync(new CreateWorkoutSplitCommand(split));

        var ids = created.Routines.Select(r => r.Id).ToList();
        ids.Should().OnlyHaveUniqueItems().And.NotContain(string.Empty);
        ids[1].Should().Be("x", "id válido e único é preservado");
    }

    [Fact]
    public async Task Create_NoLimite_Recusa()
    {
        SetupSplitsDoUsuario(Enumerable.Range(0, CreateWorkoutSplitCommandHandler.MaxSplitsPerUser)
            .Select(i => Split($"s{i}", i)).ToArray());
        var sut = new CreateWorkoutSplitCommandHandler(_repoMock.Object, _contextMock.Object);

        var act = () => sut.HandleAsync(new CreateWorkoutSplitCommand(new WorkoutSplit { Title = "Mais uma" }));

        await act.Should().ThrowAsync<BadRequestException>();
        _repoMock.Verify(r => r.CreateAsync(It.IsAny<WorkoutSplit>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Create_SemUsuario_FalhaFechado()
    {
        _contextMock.Setup(c => c.UserId).Returns((string?)null);
        var sut = new CreateWorkoutSplitCommandHandler(_repoMock.Object, _contextMock.Object);

        var act = () => sut.HandleAsync(new CreateWorkoutSplitCommand(new WorkoutSplit { Title = "X" }));

        await act.Should().ThrowAsync<ForbiddenException>();
    }

    // ──── Update ────

    [Fact]
    public async Task Update_TrocaConteudoMasPreservaPosicaoDonoECriacao()
    {
        var criadoEm = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var existente = new WorkoutSplit { Id = "s1", ProfileId = "user-1", Title = "Velho", Position = 3, CreatedAt = criadoEm };
        _repoMock.Setup(r => r.GetByIdAsync("s1", It.IsAny<CancellationToken>())).ReturnsAsync(existente);
        var sut = new UpdateWorkoutSplitCommandHandler(_repoMock.Object, _contextMock.Object);

        var updated = await sut.HandleAsync(new UpdateWorkoutSplitCommand("s1", new WorkoutSplit
        {
            Title = "Novo",
            ProfileId = "outro-user",
            Position = 0,
            CreatedAt = DateTime.UtcNow,
            Routines = { new WorkoutRoutine { Title = "Push" } }
        }));

        updated.Title.Should().Be("Novo");
        updated.Position.Should().Be(3);
        updated.ProfileId.Should().Be("user-1");
        updated.CreatedAt.Should().Be(criadoEm);
        updated.Routines.Single().Id.Should().NotBeNullOrEmpty();
        _repoMock.Verify(r => r.Update("s1", existente), Times.Once);
    }

    [Fact]
    public async Task Update_DivisaoDeOutroUsuario_Responde404()
    {
        _repoMock.Setup(r => r.GetByIdAsync("s1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new WorkoutSplit { Id = "s1", ProfileId = "outro-user", Title = "Alheio" });
        var sut = new UpdateWorkoutSplitCommandHandler(_repoMock.Object, _contextMock.Object);

        var act = () => sut.HandleAsync(new UpdateWorkoutSplitCommand("s1", new WorkoutSplit { Title = "Hack" }));

        await act.Should().ThrowAsync<NotFoundException>();
        _repoMock.Verify(r => r.Update(It.IsAny<string>(), It.IsAny<WorkoutSplit>()), Times.Never);
    }

    // ──── Delete ────

    [Fact]
    public async Task Delete_RemoveEFechaBuracoNaNumeracao()
    {
        var a = Split("a", 0);
        var b = Split("b", 1);
        var c = Split("c", 2);
        SetupSplitsDoUsuario(a, b, c);
        var sut = new DeleteWorkoutSplitCommandHandler(_repoMock.Object, _contextMock.Object);

        await sut.HandleAsync(new DeleteWorkoutSplitCommand("b"));

        _repoMock.Verify(r => r.DeleteAsync("b", It.IsAny<CancellationToken>()), Times.Once);
        a.Position.Should().Be(0);
        c.Position.Should().Be(1);
        _repoMock.Verify(r => r.Update("a", It.IsAny<WorkoutSplit>()), Times.Never);
    }

    [Fact]
    public async Task Delete_IdQueNaoEDoUsuario_NaoApagaNada()
    {
        SetupSplitsDoUsuario(Split("a", 0));
        var sut = new DeleteWorkoutSplitCommandHandler(_repoMock.Object, _contextMock.Object);

        await sut.HandleAsync(new DeleteWorkoutSplitCommand("de-outro-user"));

        _repoMock.Verify(r => r.DeleteAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ──── Reorder ────

    [Fact]
    public async Task Reorder_AplicaANovaOrdem()
    {
        var a = Split("a", 0);
        var b = Split("b", 1);
        var c = Split("c", 2);
        SetupSplitsDoUsuario(a, b, c);
        var sut = new ReorderWorkoutSplitsCommandHandler(_repoMock.Object, _contextMock.Object);

        var result = await sut.HandleAsync(new ReorderWorkoutSplitsCommand(new[] { "c", "a", "b" }));

        result.Select(s => s.Id).Should().Equal("c", "a", "b");
        result.Select(s => s.Position).Should().Equal(0, 1, 2);
    }

    [Theory]
    [InlineData("a,b")]         // falta uma (tela desatualizada)
    [InlineData("a,b,c,d")]     // sobra uma
    [InlineData("a,a,b")]       // repetida
    [InlineData("a,b,alheia")]  // id de outro usuário
    public async Task Reorder_ListaQueNaoConfere_Recusa(string csv)
    {
        SetupSplitsDoUsuario(Split("a", 0), Split("b", 1), Split("c", 2));
        var sut = new ReorderWorkoutSplitsCommandHandler(_repoMock.Object, _contextMock.Object);

        var act = () => sut.HandleAsync(new ReorderWorkoutSplitsCommand(csv.Split(',')));

        await act.Should().ThrowAsync<BadRequestException>();
        _repoMock.Verify(r => r.Update(It.IsAny<string>(), It.IsAny<WorkoutSplit>()), Times.Never);
    }

    // ──── Queries ────

    [Fact]
    public async Task GetSplits_DevolveNaOrdemDePosicao()
    {
        _repoMock
            .Setup(r => r.FindReadOnlyAsync(It.IsAny<Expression<Func<WorkoutSplit, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<WorkoutSplit> { Split("b", 1), Split("c", 2), Split("a", 0) });
        var sut = new GetWorkoutSplitsQueryHandler(_repoMock.Object, _contextMock.Object);

        var result = await sut.HandleAsync(new GetWorkoutSplitsQuery());

        result.Select(s => s.Id).Should().Equal("a", "b", "c");
    }

    [Fact]
    public async Task GetSplits_FiltraPeloEscopoPessoal()
    {
        Expression<Func<WorkoutSplit, bool>>? filtro = null;
        _repoMock
            .Setup(r => r.FindReadOnlyAsync(It.IsAny<Expression<Func<WorkoutSplit, bool>>>(), It.IsAny<CancellationToken>()))
            .Callback((Expression<Func<WorkoutSplit, bool>> f, CancellationToken _) => filtro = f)
            .ReturnsAsync(new List<WorkoutSplit>());
        var sut = new GetWorkoutSplitsQueryHandler(_repoMock.Object, _contextMock.Object);

        await sut.HandleAsync(new GetWorkoutSplitsQuery());

        var predicado = filtro!.Compile();
        predicado(new WorkoutSplit { ProfileId = "user-1" }).Should().BeTrue();
        predicado(new WorkoutSplit { ProfileId = "outro-user" }).Should().BeFalse();
        predicado(new WorkoutSplit { ProfileId = null }).Should().BeFalse();
    }
}
