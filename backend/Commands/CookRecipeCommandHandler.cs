using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Architecture.Events;
using HomeSync.Api.DomainEvents;
using HomeSync.Api.Features.Recipes;
using HomeSync.Api.Services;

namespace HomeSync.Api.Commands;

public class CookRecipeCommandHandler : ICommandHandler<CookRecipeCommand, List<string>>
{
    private readonly IMediatorBus _mediator;
    private readonly IUserContext _userContext;
    private readonly IDomainEventDispatcher _domainEventDispatcher;

    public CookRecipeCommandHandler(
        IMediatorBus mediator,
        IUserContext userContext,
        IDomainEventDispatcher domainEventDispatcher)
    {
        _mediator = mediator;
        _userContext = userContext;
        _domainEventDispatcher = domainEventDispatcher;
    }

    public async Task<List<string>> HandleAsync(CookRecipeCommand command, CancellationToken cancellationToken = default)
    {
        var recipe = await _mediator.QueryAsync(new GetRecipeByIdQuery(command.RecipeId), cancellationToken);
        if (recipe is null)
        {
            throw new Exceptions.NotFoundException("Receita não encontrada.");
        }

        var profileId = _userContext.ActiveProfileId;
        var userId = _userContext.UserId;
        var userName = _userContext.UserName ?? _userContext.UserEmail ?? "Usuário";

        double multiplier = (double)command.Servings / Math.Max(recipe.Servings, 1);
        var actionsLog = new List<string>();

        // Gera o log de previsão de baixa imediatamente para o chamador
        foreach (var ing in recipe.Ingredients)
        {
            actionsLog.Add($"{ing.Quantity * multiplier} {ing.Unit} de {ing.Name}");
        }

        // Publica o evento de domínio para ser processado de forma assíncrona
        var domainEvent = new RecipeCookedEvent(
            recipe.Id!,
            recipe.Title,
            command.Servings,
            multiplier,
            profileId,
            userId,
            userName,
            recipe.Ingredients
        );
        _domainEventDispatcher.Publish(domainEvent);

        return actionsLog;
    }
}
