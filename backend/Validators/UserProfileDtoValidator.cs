using FluentValidation;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.DTOs.Responses;

namespace HomeSync.Api.Validators;

public class UserProfileDtoValidator : AbstractValidator<UserProfileDto>
{
    public UserProfileDtoValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("O nome do perfil é obrigatório.")
            .MaximumLength(50).WithMessage("O nome do perfil não pode passar de 50 caracteres.");
    }
}
