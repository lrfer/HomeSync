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

        // R20-B8: teto de entradas — 7 dias × algumas refeições; 100 é folgado e evita coleção
        // JSON ilimitada vinda do cliente.
        RuleFor(x => x.Entries)
            .Must(e => e == null || e.Count <= 100).WithMessage("O plano semanal não pode ter mais de 100 entradas.");
    }
}
