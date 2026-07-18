using FluentValidation;

namespace HomeSync.Api.Validators;

/// <summary>
/// Política de senha ÚNICA, reutilizada por cadastro, troca e redefinição de senha.
/// R20-B2: antes só o cadastro validava; reset/troca gravavam qualquer senha ("1"/vazia),
/// furando a política — um token de reset capturado permitia definir senha fraca.
/// </summary>
public static class PasswordRules
{
    public static IRuleBuilderOptions<T, string> ApplyPasswordPolicy<T>(this IRuleBuilder<T, string> rule)
    {
        return rule
            .NotEmpty().WithMessage("error.validation.required")
            .MinimumLength(8).WithMessage("error.validation.minLength")
            .Matches(@"[A-Z]").WithMessage("error.validation.passwordUppercase")
            .Matches(@"[0-9]").WithMessage("error.validation.passwordNumber")
            .Matches(@"[^a-zA-Z0-9]").WithMessage("error.validation.passwordSpecialChar");
    }
}
