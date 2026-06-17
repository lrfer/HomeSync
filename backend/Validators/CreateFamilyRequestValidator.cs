using FluentValidation;
using HomeSync.Api.DTOs.Requests;

namespace HomeSync.Api.Validators;

public class CreateFamilyRequestValidator : AbstractValidator<CreateFamilyRequest>
{
    public CreateFamilyRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Nome da família é obrigatório.")
            .MaximumLength(100).WithMessage("Nome da família não pode passar de 100 caracteres.");
    }
}
