using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.DomainEvents;
using HomeSync.Api.Architecture.Events;
using HomeSync.Api.Features.Shopping.Services;
using HomeSync.Api.Services;

namespace HomeSync.Api.Features.Shopping;

public record UpdateShoppingItemCommand(string Id, ShoppingItem Item, string? TagPath = null) : ICommand;

public class UpdateShoppingItemCommandHandler : ICommandHandler<UpdateShoppingItemCommand>
{
    private readonly IRepository<ShoppingItem> _shoppingItemRepository;
    private readonly IDomainEventDispatcher _domainEventDispatcher;
    private readonly IShoppingTagResolver _tagResolver;
    private readonly IUserContext _userContext;

    public UpdateShoppingItemCommandHandler(
        IRepository<ShoppingItem> shoppingItemRepository,
        IDomainEventDispatcher domainEventDispatcher,
        IShoppingTagResolver tagResolver,
        IUserContext userContext)
    {
        _shoppingItemRepository = shoppingItemRepository;
        _domainEventDispatcher = domainEventDispatcher;
        _tagResolver = tagResolver;
        _userContext = userContext;
    }

    public async Task HandleAsync(UpdateShoppingItemCommand command, CancellationToken cancellationToken = default)
    {
        var item = command.Item;
        item.ProfileId = _userContext.GetRequiredActiveProfileId();
        var existing = await _shoppingItemRepository.GetByIdAsync(command.Id);

        var fId = _userContext.FamilyId ?? _userContext.UserId;
        var userId = _userContext.UserId;
        var userName = _userContext.UserName ?? _userContext.UserEmail ?? "Usuário";

        if (existing != null)
        {
            // Autoria é de quem CRIOU: editar não transfere. O DTO não carrega o campo, então sem
            // isto o Map traz null e o item perde o autor a cada edição.
            item.CreatedByUserId = existing.CreatedByUserId;

            // Um PUT parcial (o cliente marca o item mandando o DTO sem TagId) não pode
            // desenraizar o item da árvore — sem caminho novo, o atual permanece.
            item.TagId = !string.IsNullOrEmpty(item.TagId) || !string.IsNullOrEmpty(command.TagPath)
                ? await _tagResolver.ResolveForItemAsync(item.TagId, command.TagPath, cancellationToken)
                : existing.TagId;

            // R24-B1: a marcação NÃO vem pelo PUT — só por PATCH /check (SetShoppingItemCheckedCommand).
            // O DTO do PUT carrega o IsChecked da tela de quem editou; se essa tela ainda não tinha
            // recebido a marcação de outro comprador, editar o preço DESMARCAVA o item em silêncio.
            // É o espelho do bug de 2026-09-16 (PUT de marcação sobrescrevendo preço).
            item.IsChecked = existing.IsChecked;
            item.CheckedAt = existing.CheckedAt;
            _domainEventDispatcher.Publish(new ShoppingItemEditedEvent(item.Name, fId, userId, userName));
        }
        _shoppingItemRepository.Update(command.Id, item);
    }
}
