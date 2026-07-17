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

        // R20-B8: o banco corta Description em 2000 (AppDbContext) — sem este teto, um payload maior
        // dava erro 500 em vez de um 400 limpo.
        RuleFor(x => x.Description)
            .MaximumLength(2000).WithMessage("A descrição não pode passar de 2000 caracteres.");

        RuleFor(x => x.PrepTime)
            .GreaterThan(0).WithMessage("O tempo de preparo estimado deve ser maior que zero.");

        RuleFor(x => x.Servings)
            .GreaterThan(0).WithMessage("O rendimento da receita deve ser no mínimo 1 porção.");

        RuleFor(x => x.Ingredients)
            .NotEmpty().WithMessage("A receita deve conter pelo menos um ingrediente.")
            .Must(i => i == null || i.Count <= 100).WithMessage("A receita não pode ter mais de 100 ingredientes.");

        // Teto de passos evita coleção JSON ilimitada (a convenção HaveMaxLength(255) só cobre
        // colunas string escalares, não listas serializadas).
        RuleFor(x => x.Steps)
            .Must(s => s == null || s.Count <= 100).WithMessage("A receita não pode ter mais de 100 passos.");
    }
}
