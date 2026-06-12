using FluentValidation;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.DTOs.Responses;

namespace HomeSync.Api.Validators;

public class MealPlanDtoValidator : AbstractValidator<MealPlanDto>
{
    public MealPlanDtoValidator()
    {
        RuleFor(x => x.WeekStartDate)
            .NotEmpty().WithMessage("A data de início da semana é obrigatória.");
    }
}
