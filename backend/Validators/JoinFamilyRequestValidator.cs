using FluentValidation;
using HomeSync.Api.DTOs.Requests;

namespace HomeSync.Api.Validators;

public class JoinFamilyRequestValidator : AbstractValidator<JoinFamilyRequest>
{
    public JoinFamilyRequestValidator()
    {
        RuleFor(x => x.FamilyCode)
            .NotEmpty().WithMessage("Código da família é obrigatório.")
            .Length(6).WithMessage("Código da família deve ter exatamente 6 caracteres.");
    }
}
