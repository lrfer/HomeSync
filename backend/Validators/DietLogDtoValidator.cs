using FluentValidation;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.DTOs.Responses;

namespace HomeSync.Api.Validators;

public class DietLogDtoValidator : AbstractValidator<DietLogDto>
{
    public DietLogDtoValidator()
    {
        RuleFor(x => x.Date)
            .NotEmpty().WithMessage("error.validation.required");

        RuleFor(x => x.CalorieGoal)
            .GreaterThanOrEqualTo(0).When(x => x.CalorieGoal.HasValue).WithMessage("error.validation.greaterThanOrEqualToZero");

        RuleFor(x => x.ProteinGoal)
            .GreaterThanOrEqualTo(0).When(x => x.ProteinGoal.HasValue).WithMessage("error.validation.greaterThanOrEqualToZero");

        RuleFor(x => x.CarbGoal)
            .GreaterThanOrEqualTo(0).When(x => x.CarbGoal.HasValue).WithMessage("error.validation.greaterThanOrEqualToZero");

        RuleFor(x => x.FatGoal)
            .GreaterThanOrEqualTo(0).When(x => x.FatGoal.HasValue).WithMessage("error.validation.greaterThanOrEqualToZero");
    }
}
