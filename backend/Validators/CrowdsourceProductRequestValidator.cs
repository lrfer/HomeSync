using FluentValidation;
using HomeSync.Api.DTOs.Requests;

namespace HomeSync.Api.Validators;

public class CrowdsourceProductRequestValidator : AbstractValidator<CrowdsourceProductRequest>
{
    public CrowdsourceProductRequestValidator()
    {
        RuleFor(x => x.Barcode)
            .NotEmpty().WithMessage("error.validation.barcodeRequired")
            .Matches(@"^\d{8,14}$").WithMessage("error.validation.barcodeInvalidFormat");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("error.validation.nameRequired")
            .MaximumLength(200).WithMessage("error.validation.nameTooLong");

        RuleFor(x => x.Brand)
            .NotEmpty().WithMessage("error.validation.brandRequired")
            .MaximumLength(200).WithMessage("error.validation.brandTooLong");

        RuleFor(x => x.Calories)
            .GreaterThanOrEqualTo(0).WithMessage("error.validation.macrosMustBePositive")
            .LessThanOrEqualTo(10000).WithMessage("error.validation.macrosTooHigh");

        RuleFor(x => x.Carbs)
            .GreaterThanOrEqualTo(0).WithMessage("error.validation.macrosMustBePositive")
            .LessThanOrEqualTo(1000).WithMessage("error.validation.macrosTooHigh");

        RuleFor(x => x.Proteins)
            .GreaterThanOrEqualTo(0).WithMessage("error.validation.macrosMustBePositive")
            .LessThanOrEqualTo(1000).WithMessage("error.validation.macrosTooHigh");

        RuleFor(x => x.Fats)
            .GreaterThanOrEqualTo(0).WithMessage("error.validation.macrosMustBePositive")
            .LessThanOrEqualTo(1000).WithMessage("error.validation.macrosTooHigh");

        RuleFor(x => x.Fiber)
            .GreaterThanOrEqualTo(0).WithMessage("error.validation.macrosMustBePositive")
            .LessThanOrEqualTo(1000).WithMessage("error.validation.macrosTooHigh");

        RuleFor(x => x.Sodium)
            .GreaterThanOrEqualTo(0).WithMessage("error.validation.macrosMustBePositive")
            .LessThanOrEqualTo(100000).WithMessage("error.validation.macrosTooHigh");
    }
}
