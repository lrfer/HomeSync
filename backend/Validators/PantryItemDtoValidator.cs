using FluentValidation;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.DTOs.Responses;

namespace HomeSync.Api.Validators;

public class PantryItemDtoValidator : AbstractValidator<PantryItemDto>
{
    public PantryItemDtoValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("error.validation.required")
            .MaximumLength(100).WithMessage("error.validation.maxLength");

        RuleFor(x => x.Quantity)
            .GreaterThanOrEqualTo(0).WithMessage("error.validation.notNegative");

        RuleFor(x => x.Unit)
            .NotEmpty().WithMessage("error.validation.required");

        RuleFor(x => x.Price)
            .GreaterThanOrEqualTo(0m).When(x => x.Price.HasValue).WithMessage("error.validation.notNegative");
    }
}
