using FluentValidation;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.DTOs.Responses;

namespace HomeSync.Api.Validators;

public class RecipeDtoValidator : AbstractValidator<RecipeDto>
{
    public RecipeDtoValidator()
    {
        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("O título da receita é obrigatório.")
            .MaximumLength(150).WithMessage("O título não pode passar de 150 caracteres.");

        RuleFor(x => x.PrepTime)
            .GreaterThan(0).WithMessage("O tempo de preparo estimado deve ser maior que zero.");

        RuleFor(x => x.Servings)
            .GreaterThan(0).WithMessage("O rendimento da receita deve ser no mínimo 1 porção.");

        RuleFor(x => x.Ingredients)
            .NotEmpty().WithMessage("A receita deve conter pelo menos um ingrediente.");
    }
}
