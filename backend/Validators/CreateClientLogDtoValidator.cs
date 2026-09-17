using FluentValidation;
using HomeSync.Api.DTOs.Requests;

namespace HomeSync.Api.Validators;

/// <summary>
/// R22-F1: <c>POST /logs/client</c> passou a ser anônimo para que crash na tela de login também
/// seja capturado. Sendo anônimo, precisa de teto de tamanho — senão vira canal de escrita
/// ilimitada na tabela de logs (o rate limit por IP restringe a FREQUÊNCIA, não o VOLUME por
/// requisição). Os limites são folgados para um stack trace real e apertados para abuso.
/// </summary>
public class CreateClientLogDtoValidator : AbstractValidator<CreateClientLogDto>
{
    public CreateClientLogDtoValidator()
    {
        RuleFor(x => x.Level)
            .NotEmpty().WithMessage("error.validation.required")
            .Must(level => level is "Debug" or "Info" or "Warning" or "Error" or "Fatal")
            .WithMessage("error.validation.invalidLogLevel");

        RuleFor(x => x.Message)
            .NotEmpty().WithMessage("error.validation.required")
            .MaximumLength(2000).WithMessage("error.validation.maxLength");

        RuleFor(x => x.StackTrace)
            .MaximumLength(10000).WithMessage("error.validation.maxLength");

        RuleFor(x => x.Source).MaximumLength(100).WithMessage("error.validation.maxLength");
        RuleFor(x => x.RequestPath).MaximumLength(500).WithMessage("error.validation.maxLength");
        RuleFor(x => x.RequestMethod).MaximumLength(10).WithMessage("error.validation.maxLength");
        RuleFor(x => x.DeviceDetails).MaximumLength(500).WithMessage("error.validation.maxLength");
        RuleFor(x => x.UserEmail).MaximumLength(320).WithMessage("error.validation.maxLength");
    }
}
