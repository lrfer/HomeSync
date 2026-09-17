using System;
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

/// <summary>
/// <paramref name="TagPath"/> é o caminho digitado no cadastro ("mercado/carne"); os níveis que
/// faltarem são criados. Ignorado quando o item já traz um <c>TagId</c> válido do perfil.
/// </summary>
public record CreateShoppingItemCommand(ShoppingItem Item, string? TagPath = null) : ICommand<ShoppingItem>;

public class CreateShoppingItemCommandHandler : ICommandHandler<CreateShoppingItemCommand, ShoppingItem>
{
    private readonly IRepository<ShoppingItem> _shoppingItemRepository;
    private readonly IDomainEventDispatcher _domainEventDispatcher;
    private readonly IShoppingTagResolver _tagResolver;
    private readonly IUserContext _userContext;

    public CreateShoppingItemCommandHandler(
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

    public async Task<ShoppingItem> HandleAsync(CreateShoppingItemCommand command, CancellationToken cancellationToken = default)
    {
        var item = command.Item;
        item.ProfileId = _userContext.GetRequiredActiveProfileId();
        item.CreatedByUserId = _userContext.UserId;
        item.CreatedAt = DateTime.UtcNow;
        // R20-B7: um item recém-criado nunca nasce "comprado". Zerar IsChecked/CheckedAt impede que
        // um POST forjado (IsChecked=true + CheckedAt arbitrário) entre direto nos relatórios de
        // gastos/histórico de preço (que filtram por IsChecked && CheckedAt).
        item.IsChecked = false;
        item.CheckedAt = null;
        // Todo item tem exatamente um caminho de tag (D3); sem caminho informado, cai na "Geral" (D4).
        item.TagId = await _tagResolver.ResolveForItemAsync(item.TagId, command.TagPath, cancellationToken);
        await _shoppingItemRepository.CreateAsync(item);

        var profileId = _userContext.FamilyId ?? _userContext.UserId;
        var userId = _userContext.UserId;
        var userName = _userContext.UserName ?? _userContext.UserEmail ?? "Usuário";
        _domainEventDispatcher.Publish(new ShoppingItemCreatedEvent(item.Name, item.Quantity, item.Unit, profileId, userId, userName));

        return item;
    }
}
