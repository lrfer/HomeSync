using FluentValidation;
using HomeSync.Api.DTOs.Requests;

namespace HomeSync.Api.Validators;

public class RecordPurchaseItemRequestValidator : AbstractValidator<RecordPurchaseItemRequest>
{
    public RecordPurchaseItemRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("error.validation.required")
            .MaximumLength(100).WithMessage("error.validation.maxLength");

        RuleFor(x => x.Quantity)
            .GreaterThan(0).WithMessage("error.validation.greaterThanZero");

        RuleFor(x => x.Unit)
            .MaximumLength(30).WithMessage("error.validation.maxLength");

        RuleFor(x => x.Price)
            .GreaterThanOrEqualTo(0m).When(x => x.Price.HasValue).WithMessage("error.validation.notNegative");

        RuleFor(x => x.PantryType)
            .Must(t => t == null || t == "Food" || t == "Hygiene" || t == "Cleaning" || t == "Others")
            .WithMessage("error.validation.invalid");
    }
}

public class RecordPurchaseRequestValidator : AbstractValidator<RecordPurchaseRequest>
{
    public RecordPurchaseRequestValidator()
    {
        RuleFor(x => x.ScopeTagId)
            .MaximumLength(255).WithMessage("error.validation.invalidScope");

        RuleFor(x => x.Source)
            .MaximumLength(50).WithMessage("error.validation.maxLength");

        // Uma nota fiscal real tem dezenas de linhas; 500 é teto contra payload ilimitado.
        RuleFor(x => x.Items)
            .NotEmpty().WithMessage("error.noItemSent")
            .Must(items => items == null || items.Count <= 500).WithMessage("error.validation.maxLength");

        RuleForEach(x => x.Items).SetValidator(new RecordPurchaseItemRequestValidator());
    }
}

public class ReplacePurchaseRecordItemsRequestValidator : AbstractValidator<ReplacePurchaseRecordItemsRequest>
{
    public ReplacePurchaseRecordItemsRequestValidator()
    {
        RuleFor(x => x.Items)
            .NotNull().WithMessage("error.validation.required")
            .Must(items => items == null || items.Count <= 500).WithMessage("error.validation.maxLength");

        RuleForEach(x => x.Items).SetValidator(new RecordPurchaseItemRequestValidator());
    }
}
