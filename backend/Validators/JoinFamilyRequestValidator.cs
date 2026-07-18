using FluentValidation;
using HomeSync.Api.DTOs.Requests;

namespace HomeSync.Api.Validators;

public class JoinFamilyRequestValidator : AbstractValidator<JoinFamilyRequest>
{
    public JoinFamilyRequestValidator()
    {
        RuleFor(x => x.FamilyCode)
            .NotEmpty().WithMessage("error.validation.required")
            .Length(6).WithMessage("error.validation.exactLength");
    }
}
