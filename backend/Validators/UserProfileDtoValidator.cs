using FluentValidation;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.DTOs.Responses;

namespace HomeSync.Api.Validators;

public class UserProfileDtoValidator : AbstractValidator<UserProfileDto>
{
    public UserProfileDtoValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("error.validation.required")
            .MaximumLength(50).WithMessage("error.validation.maxLength");
    }
}
