using FluentValidation;
using HomeSync.Api.DTOs.Requests;

namespace HomeSync.Api.Validators;

// R20-B2: aplica a política de senha na troca de senha (antes: nenhuma validação).
public class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(x => x.CurrentPassword)
            .NotEmpty().WithMessage("error.validation.required");

        RuleFor(x => x.NewPassword).ApplyPasswordPolicy();
    }
}
