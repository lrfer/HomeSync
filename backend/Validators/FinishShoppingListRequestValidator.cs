using FluentValidation;
using HomeSync.Api.DTOs.Requests;

namespace HomeSync.Api.Validators;

// R20-B8: teto na lista de IDs marcados — evita payload ilimitado no fechamento de compras.
public class FinishShoppingListRequestValidator : AbstractValidator<FinishShoppingListRequest>
{
    public FinishShoppingListRequestValidator()
    {
        RuleFor(x => x.ScopeTagId)
            .MaximumLength(255).WithMessage("error.validation.invalidScope");

        RuleFor(x => x.CheckedIds)
            .Must(ids => ids == null || ids.Count <= 1000)
            .WithMessage("error.validation.maxLength");
    }
}
