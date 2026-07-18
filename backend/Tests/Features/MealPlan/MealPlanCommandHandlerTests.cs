using FluentAssertions;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Exceptions;
using HomeSync.Api.Features.MealPlan;
using HomeSync.Api.Features.MealPlan.Services;
using HomeSync.Api.Features.Pantry;
using HomeSync.Api.Features.Recipes;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Moq;
using MealPlanModel = HomeSync.Api.Models.MealPlan;

namespace HomeSync.Api.Tests.Features.MealPlan;

public class MealPlanCommandHandlerTests
{
    private readonly Mock<IRepository<MealPlanModel>> _repoMock = new();
    private readonly Mock<IUserContext> _contextMock = new();

    // ──── UpsertMealPlanCommandHandler ────

    [Fact]
    public async Task Upsert_SemPlanoExistente_ChamaCreateAsync()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _repoMock
            .Setup(r => r.FindOneAsync(It.IsAny<System.Linq.Expressions.Expression<Func<MealPlanModel, bool>>>()))
            .ReturnsAsync((MealPlanModel?)null);

        var sut = new UpsertMealPlanCommandHandler(new MealPlanWriter(_repoMock.Object, _contextMock.Object));
        var plano = new MealPlanModel { WeekStartDate = new DateTime(2026, 6, 16) };

        await sut.HandleAsync(new UpsertMealPlanCommand(plano));

        _repoMock.Verify(r => r.CreateAsync(It.IsAny<MealPlanModel>()), Times.Once);
        _repoMock.Verify(r => r.Update(It.IsAny<string>(), It.IsAny<MealPlanModel>()), Times.Never);
    }

    [Fact]
    public async Task Upsert_ComPlanoExistente_ChamaUpdateAsyncComMesmoId()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        var existente = new MealPlanModel { Id = "plan-existing", WeekStartDate = new DateTime(2026, 6, 16) };
        _repoMock
            .Setup(r => r.FindOneAsync(It.IsAny<System.Linq.Expressions.Expression<Func<MealPlanModel, bool>>>()))
            .ReturnsAsync(existente);

        var sut = new UpsertMealPlanCommandHandler(new MealPlanWriter(_repoMock.Object, _contextMock.Object));
        var plano = new MealPlanModel { WeekStartDate = new DateTime(2026, 6, 17) };

        var resultado = await sut.HandleAsync(new UpsertMealPlanCommand(plano));

        _repoMock.Verify(r => r.Update("plan-existing", It.IsAny<MealPlanModel>()), Times.Once);
        _repoMock.Verify(r => r.CreateAsync(It.IsAny<MealPlanModel>()), Times.Never);
        resultado.Id.Should().Be("plan-existing");
    }

    [Fact]
    public async Task Upsert_NormalizaWeekStartDateParaUtcMidnight()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _repoMock
            .Setup(r => r.FindOneAsync(It.IsAny<System.Linq.Expressions.Expression<Func<MealPlanModel, bool>>>()))
            .ReturnsAsync((MealPlanModel?)null);

        var sut = new UpsertMealPlanCommandHandler(new MealPlanWriter(_repoMock.Object, _contextMock.Object));
        var plano = new MealPlanModel { WeekStartDate = new DateTime(2026, 6, 16, 14, 30, 0, DateTimeKind.Unspecified) };

        var resultado = await sut.HandleAsync(new UpsertMealPlanCommand(plano));

        resultado.WeekStartDate.TimeOfDay.Should().Be(TimeSpan.Zero);
        resultado.WeekStartDate.Kind.Should().Be(DateTimeKind.Utc);
    }

    [Fact]
    public async Task Upsert_DefineProfileIdDoContexto()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-abc");
        _repoMock
            .Setup(r => r.FindOneAsync(It.IsAny<System.Linq.Expressions.Expression<Func<MealPlanModel, bool>>>()))
            .ReturnsAsync((MealPlanModel?)null);

        var sut = new UpsertMealPlanCommandHandler(new MealPlanWriter(_repoMock.Object, _contextMock.Object));
        var plano = new MealPlanModel { WeekStartDate = DateTime.UtcNow };

        var resultado = await sut.HandleAsync(new UpsertMealPlanCommand(plano));

        resultado.ProfileId.Should().Be("profile-abc");
    }

    [Fact]
    public async Task Upsert_DevePreservarCreatedAtExistente()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-abc");
        var dataCriacao = new DateTime(2025, 01, 01, 10, 0, 0, DateTimeKind.Utc);
        
        var existing = new MealPlanModel { WeekStartDate = DateTime.UtcNow, CreatedAt = dataCriacao };
        _repoMock
            .Setup(r => r.FindOneAsync(It.IsAny<System.Linq.Expressions.Expression<Func<MealPlanModel, bool>>>()))
            .ReturnsAsync(existing);

        var sut = new UpsertMealPlanCommandHandler(new MealPlanWriter(_repoMock.Object, _contextMock.Object));
        var plano = new MealPlanModel { WeekStartDate = DateTime.UtcNow, CreatedAt = default };

        var resultado = await sut.HandleAsync(new UpsertMealPlanCommand(plano));

        resultado.CreatedAt.Should().Be(dataCriacao);
    }

    // ──── DeleteMealPlanCommandHandler ────

    [Fact]
    public async Task Delete_DoProprioPerfil_ChamaDeleteAsyncComIdCorreto()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _repoMock.Setup(r => r.GetByIdAsync("plan-xyz", It.IsAny<CancellationToken>()))
                 .ReturnsAsync(new MealPlanModel { Id = "plan-xyz", ProfileId = "profile-1" });
        var sut = new DeleteMealPlanCommandHandler(_repoMock.Object, _contextMock.Object);

        await sut.HandleAsync(new DeleteMealPlanCommand("plan-xyz"));

        _repoMock.Verify(r => r.DeleteAsync("plan-xyz", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Delete_DeOutroPerfil_LancaForbidden_NaoDeleta()
    {
        // R17-S3: não pode excluir o plano de outro perfil (IDOR).
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _repoMock.Setup(r => r.GetByIdAsync("plan-alheio", It.IsAny<CancellationToken>()))
                 .ReturnsAsync(new MealPlanModel { Id = "plan-alheio", ProfileId = "outro-perfil" });
        var sut = new DeleteMealPlanCommandHandler(_repoMock.Object, _contextMock.Object);

        var act = async () => await sut.HandleAsync(new DeleteMealPlanCommand("plan-alheio"));

        await act.Should().ThrowAsync<ForbiddenException>();
        _repoMock.Verify(r => r.DeleteAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Delete_ChamadorSemPerfilAtivo_PlanoComDono_LancaForbidden()
    {
        // Edge R17-S3 (fail-closed): ActiveProfileId vazio não vira bypass da checagem de dono.
        _contextMock.Setup(c => c.ActiveProfileId).Returns(string.Empty);
        _repoMock.Setup(r => r.GetByIdAsync("plan-dono", It.IsAny<CancellationToken>()))
                 .ReturnsAsync(new MealPlanModel { Id = "plan-dono", ProfileId = "dono-real" });
        var sut = new DeleteMealPlanCommandHandler(_repoMock.Object, _contextMock.Object);

        var act = async () => await sut.HandleAsync(new DeleteMealPlanCommand("plan-dono"));

        await act.Should().ThrowAsync<ForbiddenException>();
        _repoMock.Verify(r => r.DeleteAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Delete_PlanoLegadoSemDono_Deleta()
    {
        // Plano legado (ProfileId vazio) permanece excluível.
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _repoMock.Setup(r => r.GetByIdAsync("plan-legado", It.IsAny<CancellationToken>()))
                 .ReturnsAsync(new MealPlanModel { Id = "plan-legado", ProfileId = "" });
        var sut = new DeleteMealPlanCommandHandler(_repoMock.Object, _contextMock.Object);

        await sut.HandleAsync(new DeleteMealPlanCommand("plan-legado"));

        _repoMock.Verify(r => r.DeleteAsync("plan-legado", It.IsAny<CancellationToken>()), Times.Once);
    }
}

public class MealPlanQueryHandlerTests
{
    private readonly Mock<IRepository<MealPlanModel>> _repoMock = new();
    private readonly Mock<IUserContext> _contextMock = new();
    private readonly Mock<IMediatorBus> _mediatorMock = new();

    // ──── GetMealPlanByWeekQueryHandler ────

    [Fact]
    public async Task GetByWeek_RetornaPlanoEncontrado()
    {
        var plano = new MealPlanModel { Id = "plan-1", WeekStartDate = new DateTime(2026, 6, 16, 0, 0, 0, DateTimeKind.Utc) };
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _repoMock
            .Setup(r => r.FindOneAsync(It.IsAny<System.Linq.Expressions.Expression<Func<MealPlanModel, bool>>>()))
            .ReturnsAsync(plano);

        var sut = new GetMealPlanByWeekQueryHandler(_repoMock.Object, _contextMock.Object);

        var resultado = await sut.HandleAsync(new GetMealPlanByWeekQuery(new DateTime(2026, 6, 16)));

        resultado.Should().NotBeNull();
        resultado!.Id.Should().Be("plan-1");
    }

    [Fact]
    public async Task GetByWeek_SemPlano_RetornaNull()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _repoMock
            .Setup(r => r.FindOneAsync(It.IsAny<System.Linq.Expressions.Expression<Func<MealPlanModel, bool>>>()))
            .ReturnsAsync((MealPlanModel?)null);

        var sut = new GetMealPlanByWeekQueryHandler(_repoMock.Object, _contextMock.Object);

        var resultado = await sut.HandleAsync(new GetMealPlanByWeekQuery(DateTime.UtcNow));

        resultado.Should().BeNull();
    }

    [Fact]
    public async Task GetByWeek_ChamaFindOneAsyncUmaVez()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _repoMock
            .Setup(r => r.FindOneAsync(It.IsAny<System.Linq.Expressions.Expression<Func<MealPlanModel, bool>>>()))
            .ReturnsAsync((MealPlanModel?)null);

        var sut = new GetMealPlanByWeekQueryHandler(_repoMock.Object, _contextMock.Object);

        await sut.HandleAsync(new GetMealPlanByWeekQuery(DateTime.UtcNow));

        _repoMock.Verify(
            r => r.FindOneAsync(It.IsAny<System.Linq.Expressions.Expression<Func<MealPlanModel, bool>>>()),
            Times.Once);
    }

    // ──── GenerateMealPlanShoppingListQueryHandler ────

    [Fact]
    public async Task GenerateShoppingList_SemPlano_LancaNotFoundException()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _repoMock
            .Setup(r => r.FindOneAsync(It.IsAny<System.Linq.Expressions.Expression<Func<MealPlanModel, bool>>>()))
            .ReturnsAsync((MealPlanModel?)null);

        var sut = new GenerateMealPlanShoppingListQueryHandler(_mediatorMock.Object, _repoMock.Object, _contextMock.Object);

        var act = async () => await sut.HandleAsync(new GenerateMealPlanShoppingListQuery(DateTime.UtcNow));

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task GenerateShoppingList_CalculaQuantidadeAComprar_SubtraindoEstoque()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");

        var plano = new MealPlanModel
        {
            Id = "plan-1",
            WeekStartDate = new DateTime(2026, 6, 16, 0, 0, 0, DateTimeKind.Utc),
            Entries = [new MealPlanEntry { RecipeId = "recipe-1", Servings = 2 }]
        };
        _repoMock
            .Setup(r => r.FindOneAsync(It.IsAny<System.Linq.Expressions.Expression<Func<MealPlanModel, bool>>>()))
            .ReturnsAsync(plano);

        // Pantry: 200g de farinha disponível
        _mediatorMock
            .Setup(m => m.QueryAsync(It.IsAny<GetPantryItemsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<PantryItem> { new() { Name = "farinha", Quantity = 200, Unit = "g" } });

        // Receita: 2 porções precisam de 500g de farinha
        _mediatorMock
            .Setup(m => m.QueryAsync(It.IsAny<GetRecipesByIdsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Recipe>
            {
                new()
                {
                    Id = "recipe-1",
                    Servings = 2,
                    Ingredients = [new Ingredient { Name = "farinha", Quantity = 500, Unit = "g" }]
                }
            });

        var sut = new GenerateMealPlanShoppingListQueryHandler(_mediatorMock.Object, _repoMock.Object, _contextMock.Object);

        var resultado = await sut.HandleAsync(new GenerateMealPlanShoppingListQuery(new DateTime(2026, 6, 16)));

        // Precisa de 500g, tem 200g → deve comprar 300g
        resultado.Should().HaveCount(1);
        resultado[0].Name.Should().Be("farinha");
        resultado[0].Needed.Should().BeApproximately(300, 0.001);
    }

    [Fact]
    public async Task GenerateShoppingList_EstoqueSuficiente_NaoAparece()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");

        var plano = new MealPlanModel
        {
            Id = "plan-1",
            WeekStartDate = new DateTime(2026, 6, 16, 0, 0, 0, DateTimeKind.Utc),
            Entries = [new MealPlanEntry { RecipeId = "recipe-1", Servings = 1 }]
        };
        _repoMock
            .Setup(r => r.FindOneAsync(It.IsAny<System.Linq.Expressions.Expression<Func<MealPlanModel, bool>>>()))
            .ReturnsAsync(plano);

        // Pantry: 1000g de sal — mais do que suficiente
        _mediatorMock
            .Setup(m => m.QueryAsync(It.IsAny<GetPantryItemsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<PantryItem> { new() { Name = "sal", Quantity = 1000, Unit = "g" } });

        // Receita: precisa de 10g de sal
        _mediatorMock
            .Setup(m => m.QueryAsync(It.IsAny<GetRecipesByIdsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Recipe>
            {
                new()
                {
                    Id = "recipe-1",
                    Servings = 1,
                    Ingredients = [new Ingredient { Name = "sal", Quantity = 10, Unit = "g" }]
                }
            });

        var sut = new GenerateMealPlanShoppingListQueryHandler(_mediatorMock.Object, _repoMock.Object, _contextMock.Object);

        var resultado = await sut.HandleAsync(new GenerateMealPlanShoppingListQuery(new DateTime(2026, 6, 16)));

        resultado.Should().BeEmpty();
    }
}
