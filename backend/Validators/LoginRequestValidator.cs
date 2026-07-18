using FluentValidation;
using HomeSync.Api.DTOs.Requests;

namespace HomeSync.Api.Validators;

public class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("error.validation.required")
            .EmailAddress().WithMessage("error.validation.emailInvalid");

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("error.validation.required");
    }
}
