using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Http;

namespace HomeSync.Api.Filters;

/// <summary>
/// Filtro de ação global que executa automaticamente as validações do FluentValidation
/// para qualquer DTO recebido como argumento que possua um validador registrado.
/// </summary>
public class ValidationFilterAttribute : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        // Validar formato de ObjectId para qualquer parâmetro de rota/query chamado "id" ou terminado em "Id"
        foreach (var arg in context.ActionArguments)
        {
            if ((arg.Key.Equals("id", StringComparison.OrdinalIgnoreCase) || arg.Key.EndsWith("Id", StringComparison.OrdinalIgnoreCase)) 
                && arg.Value is string idStr)
            {
                if (!MongoDB.Bson.ObjectId.TryParse(idStr, out _))
                {
                    var problemDetails = new ProblemDetails
                    {
                        Type = "https://tools.ietf.org/html/rfc7231#section-6.5.1",
                        Title = $"Parâmetro '{arg.Key}' inválido.",
                        Status = StatusCodes.Status400BadRequest,
                        Detail = $"O identificador '{arg.Key}' informado não está em um formato de ObjectID hexadecimal de 24 caracteres válido.",
                        Instance = context.HttpContext.Request.Path
                    };
                    context.Result = new BadRequestObjectResult(problemDetails);
                    return; // Interrompe o fluxo (short-circuit)
                }
            }
        }

        foreach (var argument in context.ActionArguments.Values)
        {
            if (argument == null) continue;

            // Tenta obter o IValidator<T> para o tipo do argumento do contêiner DI
            var validatorType = typeof(IValidator<>).MakeGenericType(argument.GetType());
            var validator = context.HttpContext.RequestServices.GetService(validatorType) as IValidator;

            if (validator != null)
            {
                var validationContext = new ValidationContext<object>(argument);
                var validationResult = await validator.ValidateAsync(validationContext);

                if (!validationResult.IsValid)
                {
                    var errors = validationResult.Errors
                        .GroupBy(e => e.PropertyName)
                        .ToDictionary(
                            g => g.Key,
                            g => g.Select(e => e.ErrorMessage).ToArray()
                        );

                    var problemDetails = new ValidationProblemDetails(errors)
                    {
                        Type = "https://tools.ietf.org/html/rfc7231#section-6.5.1",
                        Title = "Um ou mais erros de validação ocorreram.",
                        Status = StatusCodes.Status400BadRequest,
                        Detail = "Verifique os erros detalhados por propriedade.",
                        Instance = context.HttpContext.Request.Path
                    };

                    context.Result = new BadRequestObjectResult(problemDetails);
                    return; // Interrompe o fluxo (short-circuit)
                }
            }
        }

        await next();
    }
}
