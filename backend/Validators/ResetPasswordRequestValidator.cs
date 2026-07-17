using FluentValidation;
using HomeSync.Api.DTOs.Requests;

namespace HomeSync.Api.Validators;

// R20-B2: aplica a política de senha na redefinição via token (antes: gravava qualquer senha).
public class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordRequestValidator()
    {
        RuleFor(x => x.Token)
            .NotEmpty().WithMessage("Token de redefinição é obrigatório.");

        RuleFor(x => x.NewPassword).ApplyPasswordPolicy();
    }
}
