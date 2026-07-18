using FluentValidation;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.DTOs.Responses;

namespace HomeSync.Api.Validators;

public class MealPlanDtoValidator : AbstractValidator<MealPlanDto>
{
    public MealPlanDtoValidator()
    {
        RuleFor(x => x.WeekStartDate)
            .NotEmpty().WithMessage("error.validation.required");

        // R20-B8: teto de entradas — 7 dias × algumas refeições; 100 é folgado e evita coleção
        // JSON ilimitada vinda do cliente.
        RuleFor(x => x.Entries)
            .Must(e => e == null || e.Count <= 100).WithMessage("error.validation.maxLength");
    }
}
