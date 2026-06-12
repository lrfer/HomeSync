using FluentValidation;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.DTOs.Responses;

namespace HomeSync.Api.Validators;

public class DietLogDtoValidator : AbstractValidator<DietLogDto>
{
    public DietLogDtoValidator()
    {
        RuleFor(x => x.Date)
            .NotEmpty().WithMessage("A data do diário é obrigatória.");

        RuleFor(x => x.CalorieGoal)
            .GreaterThanOrEqualTo(0).When(x => x.CalorieGoal.HasValue).WithMessage("A meta de calorias deve ser maior ou igual a zero.");

        RuleFor(x => x.ProteinGoal)
            .GreaterThanOrEqualTo(0).When(x => x.ProteinGoal.HasValue).WithMessage("A meta de proteína deve ser maior ou igual a zero.");

        RuleFor(x => x.CarbGoal)
            .GreaterThanOrEqualTo(0).When(x => x.CarbGoal.HasValue).WithMessage("A meta de carboidratos deve ser maior ou igual a zero.");

        RuleFor(x => x.FatGoal)
            .GreaterThanOrEqualTo(0).When(x => x.FatGoal.HasValue).WithMessage("A meta de gordura deve ser maior ou igual a zero.");
    }
}
