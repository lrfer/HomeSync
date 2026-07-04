using System;
using System.Collections.Generic;
using FluentAssertions;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Features.MealPlan;
using HomeSync.Api.Features.MealPlan.Services;
using HomeSync.Api.Features.Pantry;
using HomeSync.Api.Features.Recipes;
using HomeSync.Api.Models;
using HomeSync.Api.Services;
using Moq;
using MealPlanModel = HomeSync.Api.Models.MealPlan;

namespace HomeSync.Api.Tests.Features.MealPlan;

public class GenerateWeeklyMealPlanCommandHandlerTests
{
    [Fact]
    public async Task Handle_PersisteViaWriter_NaoDespachaUpsertPeloBus()
    {
        // R17-B4: a geração grava pelo IMealPlanWriter (mesmo escopo/UoW) e NÃO despacha
        // UpsertMealPlanCommand pelo bus (que abriria sub-transação aninhada).
        var mediator = new Mock<IMediatorBus>();
        mediator.Setup(m => m.QueryAsync(It.IsAny<GetAllRecipesQuery>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new PagedResult<Recipe> { Items = new List<Recipe>() });
        mediator.Setup(m => m.QueryAsync(It.IsAny<GetPantryItemsQuery>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new List<PantryItem>());

        var ia = new Mock<IAiAssistantService>();
        var generated = new MealPlanModel { WeekStartDate = new DateTime(2026, 6, 16) };
        ia.Setup(s => s.GenerateWeeklyMealPlanAsync(
                It.IsAny<List<Recipe>>(), It.IsAny<List<PantryItem>>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
          .ReturnsAsync(generated);

        var writer = new Mock<IMealPlanWriter>();
        writer.Setup(w => w.UpsertAsync(It.IsAny<MealPlanModel>(), It.IsAny<CancellationToken>()))
              .ReturnsAsync((MealPlanModel p, CancellationToken _) => p);

        var sut = new GenerateWeeklyMealPlanCommandHandler(mediator.Object, ia.Object, writer.Object);

        var result = await sut.HandleAsync(new GenerateWeeklyMealPlanCommand(new DateTime(2026, 6, 16)));

        result.Should().BeSameAs(generated);
        writer.Verify(w => w.UpsertAsync(generated, It.IsAny<CancellationToken>()), Times.Once);
        mediator.Verify(m => m.SendAsync(It.IsAny<UpsertMealPlanCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
