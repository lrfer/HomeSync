using FluentAssertions;
using HomeSync.Api.Controllers;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Features.Diet;
using HomeSync.Api.Features.MealPlan;
using HomeSync.Api.Models;
using HomeSync.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace HomeSync.Api.Tests.Controllers;

public class DietControllerTests : ControllerTestBase
{
    private readonly DietController _sut;

    public DietControllerTests()
    {
        var iaMock = new Mock<IAiAssistantService>();
        _sut = new DietController(MediatorMock.Object, iaMock.Object);
        SetupControllerContext(_sut);
    }

    // ──── GetByDate ────

    [Fact]
    public async Task GetByDate_LogEncontrado_Retorna200ComDto()
    {
        var date = new DateTime(2026, 6, 18);
        var log = new DietLog { Id = "dl1", Date = date, ProfileId = "p1" };
        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetDietLogByDateQuery>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(log);

        var result = await _sut.GetByDate(date);

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().BeOfType<DietLogDto>().Which.Date.Should().Be(date);
    }

    [Fact]
    public async Task GetByDate_SemLog_Retorna200ComNull()
    {
        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetDietLogByDateQuery>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync((DietLog?)null);

        var result = await _sut.GetByDate(DateTime.Today);

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().BeNull();
    }

    // ──── GetByRange ────

    [Fact]
    public async Task GetByRange_RetornaLista_Retorna200()
    {
        var from = new DateTime(2026, 6, 1);
        var to = new DateTime(2026, 6, 18);
        var logs = new List<DietLog>
        {
            new() { Id = "dl1", Date = from, ProfileId = "p1" },
            new() { Id = "dl2", Date = to, ProfileId = "p1" }
        };
        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetDietLogsByRangeQuery>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(logs);

        var result = await _sut.GetByRange(from, to);

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        var dtos = ok.Value.Should().BeOfType<List<DietLogDto>>().Subject;
        dtos.Should().HaveCount(2);
    }

    // ──── Upsert ────

    [Fact]
    public async Task Upsert_LogValido_Retorna200ComDto()
    {
        var saved = new DietLog { Id = "dl1", Date = DateTime.Today, ProfileId = "p1" };
        MediatorMock.Setup(m => m.SendAsync(It.IsAny<UpsertDietLogCommand>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(saved);

        var dto = new DietLogDto { Date = DateTime.Today };
        var result = await _sut.Upsert(dto);

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().BeOfType<DietLogDto>().Which.Date.Should().Be(DateTime.Today);
    }

    // ──── Delete ────

    [Fact]
    public async Task Delete_Retorna204()
    {
        MediatorMock.Setup(m => m.SendAsync(It.IsAny<DeleteDietLogCommand>(), It.IsAny<CancellationToken>()))
                    .Returns(Task.CompletedTask);

        var result = await _sut.Delete("dl1");

        result.Should().BeOfType<NoContentResult>();
    }

    // ──── GetPlanByWeek ────

    [Fact]
    public async Task GetPlanByWeek_PlanoEncontrado_Retorna200ComDto()
    {
        var weekStart = new DateTime(2026, 6, 15);
        var plan = new MealPlan { Id = "mp1", WeekStartDate = weekStart };
        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetMealPlanByWeekQuery>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(plan);

        var result = await _sut.GetPlanByWeek(weekStart);

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().BeOfType<MealPlanDto>().Which.WeekStartDate.Should().Be(weekStart);
    }

    [Fact]
    public async Task GetPlanByWeek_SemPlano_Retorna200ComNull()
    {
        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetMealPlanByWeekQuery>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync((MealPlan?)null);

        var result = await _sut.GetPlanByWeek(DateTime.Today);

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().BeNull();
    }

    // ──── UpsertPlan ────

    [Fact]
    public async Task UpsertPlan_PlanValido_Retorna200ComDto()
    {
        var weekStart = new DateTime(2026, 6, 15);
        var saved = new MealPlan { Id = "mp1", WeekStartDate = weekStart };
        MediatorMock.Setup(m => m.SendAsync(It.IsAny<UpsertMealPlanCommand>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(saved);

        var result = await _sut.UpsertPlan(new MealPlanDto { WeekStartDate = weekStart });

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().BeOfType<MealPlanDto>().Which.WeekStartDate.Should().Be(weekStart);
    }

    // ──── DeletePlan ────

    [Fact]
    public async Task DeletePlan_Retorna204()
    {
        MediatorMock.Setup(m => m.SendAsync(It.IsAny<DeleteMealPlanCommand>(), It.IsAny<CancellationToken>()))
                    .Returns(Task.CompletedTask);

        var result = await _sut.DeletePlan("mp1");

        result.Should().BeOfType<NoContentResult>();
    }
}
