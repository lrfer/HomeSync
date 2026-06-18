using FluentAssertions;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Validators;

namespace HomeSync.Api.Tests.Validators;

public class MealPlanDtoValidatorTests
{
    private readonly MealPlanDtoValidator _sut = new();

    [Fact]
    public async Task Validate_DtoValido_DevePassar()
    {
        var dto = new MealPlanDto { WeekStartDate = new DateTime(2026, 6, 15) };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task Validate_DtoValidoComEntradas_DevePassar()
    {
        var dto = new MealPlanDto
        {
            WeekStartDate = new DateTime(2026, 6, 15),
            Entries = new List<MealPlanEntryDto>
            {
                new() { DayOfWeek = 1, MealType = "Almoço", RecipeId = "rec-1", RecipeTitle = "Frango", Servings = 2 }
            }
        };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task Validate_DataInicioVazia_DeveRetornarErroEmWeekStartDate()
    {
        var dto = new MealPlanDto { WeekStartDate = default };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "WeekStartDate");
    }
}
