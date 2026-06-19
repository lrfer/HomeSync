using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.DomainEvents;
using HomeSync.Api.Architecture.Events;
using HomeSync.Api.Services;

namespace HomeSync.Api.Features.Shopping;

public record DeleteShoppingItemCommand(string Id) : ICommand;

public class DeleteShoppingItemCommandHandler : ICommandHandler<DeleteShoppingItemCommand>
{
    private readonly IRepository<ShoppingItem> _shoppingItemRepository;
    private readonly IDomainEventDispatcher _domainEventDispatcher;
    private readonly IUserContext _userContext;

    public DeleteShoppingItemCommandHandler(
        IRepository<ShoppingItem> shoppingItemRepository,
        IDomainEventDispatcher domainEventDispatcher,
        IUserContext userContext)
    {
        _shoppingItemRepository = shoppingItemRepository;
        _domainEventDispatcher = domainEventDispatcher;
        _userContext = userContext;
    }

    public async Task HandleAsync(DeleteShoppingItemCommand command, CancellationToken cancellationToken = default)
    {
        var existing = await _shoppingItemRepository.GetByIdAsync(command.Id);
        if (existing != null)
        {
            await _shoppingItemRepository.DeleteAsync(command.Id);
            var fId = _userContext.FamilyId ?? _userContext.UserId;
            var userId = _userContext.UserId;
            var userName = _userContext.UserName ?? _userContext.UserEmail ?? "Usuário";
            _domainEventDispatcher.Publish(new ShoppingItemDeletedEvent(existing.Name, fId, userId, userName));
        }
    }
}
