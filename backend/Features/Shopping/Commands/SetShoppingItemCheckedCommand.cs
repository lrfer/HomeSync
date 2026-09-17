using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Architecture.Events;
using HomeSync.Api.DomainEvents;
using HomeSync.Api.Exceptions;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;

namespace HomeSync.Api.Features.Shopping;

/// <summary>
/// Marca/desmarca UM item como comprado sem tocar em mais nada. O modo compras usava o PUT
/// completo com a cópia local do item: se outro comprador tinha acabado de corrigir preço ou
/// categoria, a marcação sobrescrevia com o valor velho (last-write-wins do item inteiro).
/// </summary>
public record SetShoppingItemCheckedCommand(string Id, bool IsChecked) : ICommand;

public class SetShoppingItemCheckedCommandHandler : ICommandHandler<SetShoppingItemCheckedCommand>
{
    private readonly IRepository<ShoppingItem> _shoppingItemRepository;
    private readonly IDomainEventDispatcher _domainEventDispatcher;
    private readonly IUserContext _userContext;

    public SetShoppingItemCheckedCommandHandler(
        IRepository<ShoppingItem> shoppingItemRepository,
        IDomainEventDispatcher domainEventDispatcher,
        IUserContext userContext)
    {
        _shoppingItemRepository = shoppingItemRepository;
        _domainEventDispatcher = domainEventDispatcher;
        _userContext = userContext;
    }

    public async Task HandleAsync(SetShoppingItemCheckedCommand command, CancellationToken cancellationToken = default)
    {
        var existing = await _shoppingItemRepository.GetByIdAsync(command.Id, cancellationToken);
        if (existing == null)
        {
            throw new NotFoundException("error.shoppingItemNotFound");
        }

        var profileId = _userContext.ActiveProfileId;
        if (!string.IsNullOrEmpty(profileId) && existing.ProfileId != profileId)
        {
            throw new ForbiddenException("error.accessDeniedNotYourProfile");
        }

        // Idempotente: dois toques rápidos (ou dois compradores) no mesmo estado não geram
        // evento nem escrita.
        if (existing.IsChecked == command.IsChecked) return;

        existing.ToggleChecked(command.IsChecked);
        _shoppingItemRepository.Update(existing.Id!, existing);

        var fId = _userContext.FamilyId ?? _userContext.UserId;
        var userId = _userContext.UserId;
        var userName = _userContext.UserName ?? _userContext.UserEmail ?? "Usuário";
        _domainEventDispatcher.Publish(new ShoppingItemCheckedEvent(
            existing.Name, existing.IsChecked, profileId, fId, userId, userName));
    }
}
