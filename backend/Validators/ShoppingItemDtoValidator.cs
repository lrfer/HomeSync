using FluentValidation;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.DTOs.Responses;

namespace HomeSync.Api.Validators;

public class ShoppingItemDtoValidator : AbstractValidator<ShoppingItemDto>
{
    public ShoppingItemDtoValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("O nome do item de compra é obrigatório.")
            .MaximumLength(100).WithMessage("O nome não pode passar de 100 caracteres.");

        RuleFor(x => x.Quantity)
            .GreaterThan(0).WithMessage("A quantidade de compra deve ser maior que zero.");

        RuleFor(x => x.Unit)
            .NotEmpty().WithMessage("A unidade é obrigatória (ex: g, ml, unidade).");

        RuleFor(x => x.Price)
            .GreaterThanOrEqualTo(0m).When(x => x.Price.HasValue).WithMessage("O preço não pode ser negativo.");
    }
}
