using FluentValidation;
using HomeSync.Api.DTOs.Requests;

namespace HomeSync.Api.Validators;

public class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("error.validation.required")
            .EmailAddress().WithMessage("error.validation.emailInvalid");

        RuleFor(x => x.Password).ApplyPasswordPolicy();

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("error.validation.required")
            .MaximumLength(100).WithMessage("error.validation.maxLength");
    }
}
