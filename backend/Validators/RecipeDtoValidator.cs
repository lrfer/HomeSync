using FluentValidation;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.DTOs.Responses;

namespace HomeSync.Api.Validators;

public class RecipeDtoValidator : AbstractValidator<RecipeDto>
{
    public RecipeDtoValidator()
    {
        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("error.validation.required")
            .MaximumLength(150).WithMessage("error.validation.maxLength");

        // R20-B8: o banco corta Description em 2000 (AppDbContext) — sem este teto, um payload maior
        // dava erro 500 em vez de um 400 limpo.
        RuleFor(x => x.Description)
            .MaximumLength(2000).WithMessage("error.validation.maxLength");

        RuleFor(x => x.PrepTime)
            .GreaterThan(0).WithMessage("error.validation.greaterThanZero");

        RuleFor(x => x.Servings)
            .GreaterThan(0).WithMessage("error.validation.minLength");

        RuleFor(x => x.Ingredients)
            .NotEmpty().WithMessage("error.validation.invalid")
            .Must(i => i == null || i.Count <= 100).WithMessage("error.validation.maxLength");

        // Teto de passos evita coleção JSON ilimitada (a convenção HaveMaxLength(255) só cobre
        // colunas string escalares, não listas serializadas).
        RuleFor(x => x.Steps)
            .Must(s => s == null || s.Count <= 100).WithMessage("error.validation.maxLength");
    }
}
