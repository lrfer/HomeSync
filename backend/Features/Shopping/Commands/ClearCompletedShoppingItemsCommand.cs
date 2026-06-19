using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.DomainEvents;
using HomeSync.Api.Architecture.Events;
using HomeSync.Api.Services;

namespace HomeSync.Api.Features.Shopping;

public record ClearCompletedShoppingItemsCommand : ICommand;

public class ClearCompletedShoppingItemsCommandHandler : ICommandHandler<ClearCompletedShoppingItemsCommand>
{
    private readonly IRepository<ShoppingItem> _shoppingItemRepository;
    private readonly IDomainEventDispatcher _domainEventDispatcher;
    private readonly IUserContext _userContext;

    public ClearCompletedShoppingItemsCommandHandler(
        IRepository<ShoppingItem> shoppingItemRepository,
        IDomainEventDispatcher domainEventDispatcher,
        IUserContext userContext)
    {
        _shoppingItemRepository = shoppingItemRepository;
        _domainEventDispatcher = domainEventDispatcher;
        _userContext = userContext;
    }

    public async Task HandleAsync(ClearCompletedShoppingItemsCommand command, CancellationToken cancellationToken = default)
    {
        var profileId = _userContext.ActiveProfileId;
        await _shoppingItemRepository.DeleteManyAsync(s =>
            s.IsChecked == true &&
            (string.IsNullOrEmpty(profileId) || s.ProfileId == profileId));

        var fId = _userContext.FamilyId ?? _userContext.UserId;
        var userId = _userContext.UserId;
        var userName = _userContext.UserName ?? _userContext.UserEmail ?? "Usuário";
        _domainEventDispatcher.Publish(new ShoppingItemsClearedEvent(fId, userId, userName));
    }
}
