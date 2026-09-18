using System.Linq;
using FluentValidation;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.Models;

namespace HomeSync.Api.Validators;

/// <summary>
/// R22-B4: <c>PUT /auth/update-member-role/{id}</c> não tinha validator. <c>AllowedTabs</c> nulo
/// no corpo chegava em <c>nextTabs.Contains(...)</c> e virava NullReferenceException → 500.
/// Um <c>Role</c> desconhecido também era gravado como veio, deixando o usuário num papel que
/// nenhuma policy reconhece (efetivamente sem acesso, sem erro visível).
/// </summary>
public class UpdateMemberRequestValidator : AbstractValidator<UpdateMemberRequest>
{
    public UpdateMemberRequestValidator()
    {
        RuleFor(x => x.Role)
            .NotEmpty().WithMessage("error.validation.required")
            .Must(Roles.IsValid).WithMessage("error.validation.invalidRole");

        RuleFor(x => x.AllowedTabs)
            .NotNull().WithMessage("error.validation.required")
            .Must(tabs => tabs == null || tabs.Count <= 20).WithMessage("error.validation.maxLength")
            .Must(tabs => tabs == null || tabs.All(AllowedTabs.IsValid)).WithMessage("error.validation.invalidTab");
    }
}
