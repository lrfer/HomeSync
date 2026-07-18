using System;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;

namespace HomeSync.Api.Features.Pantry;

// --- Commands ---

public record CreatePantryItemCommand(PantryItem Item) : ICommand<PantryItem>;

public record UpdatePantryItemCommand(string Id, PantryItem Item) : ICommand;

public record DeductPantryItemQuantityCommand(string Id, double QuantityUsed) : ICommand;

public record DeletePantryItemCommand(string Id) : ICommand;

// --- Handlers ---

public class CreatePantryItemCommandHandler : ICommandHandler<CreatePantryItemCommand, PantryItem>
{
    private readonly IRepository<PantryItem> _pantryRepository;
    private readonly IUserContext _userContext;

    public CreatePantryItemCommandHandler(IRepository<PantryItem> pantryRepository, IUserContext userContext)
    {
        _pantryRepository = pantryRepository;
        _userContext = userContext;
    }

    public async Task<PantryItem> HandleAsync(CreatePantryItemCommand command, CancellationToken cancellationToken = default)
    {
        var item = command.Item;
        item.ProfileId = _userContext.ActiveProfileId;
        item.CreatedAt = DateTime.UtcNow;
        item.UpdatedAt = DateTime.UtcNow;
        await _pantryRepository.CreateAsync(item, cancellationToken);
        return item;
    }
}

public class UpdatePantryItemCommandHandler : ICommandHandler<UpdatePantryItemCommand>
{
    private readonly IRepository<PantryItem> _pantryRepository;
    private readonly IUserContext _userContext;

    public UpdatePantryItemCommandHandler(IRepository<PantryItem> pantryRepository, IUserContext userContext)
    {
        _pantryRepository = pantryRepository;
        _userContext = userContext;
    }

    public async Task HandleAsync(UpdatePantryItemCommand command, CancellationToken cancellationToken = default)
    {
        var item = command.Item;
        item.ProfileId = _userContext.ActiveProfileId;
        item.UpdatedAt = DateTime.UtcNow;
        var existing = await _pantryRepository.GetByIdAsync(command.Id, cancellationToken);
        if (existing != null)
        {
            item.CreatedAt = existing.CreatedAt;
        }
        _pantryRepository.Update(command.Id, item);
    }
}

public class DeductPantryItemQuantityCommandHandler : ICommandHandler<DeductPantryItemQuantityCommand>
{
    private readonly IRepository<PantryItem> _pantryRepository;

    public DeductPantryItemQuantityCommandHandler(IRepository<PantryItem> pantryRepository)
    {
        _pantryRepository = pantryRepository;
    }

    public async Task HandleAsync(DeductPantryItemQuantityCommand command, CancellationToken cancellationToken = default)
    {
        // R17-B2: o retry por concorrência antigo era código morto — UpdateAsync só marca a entidade;
        // o SaveChanges (e portanto o DbUpdateConcurrencyException) só acontece no MediatorBus/UoW,
        // DEPOIS deste handler retornar, fora deste try. A concorrência otimista agora é real
        // (Version/uint mapeado no xmin do Postgres via IsRowVersion — commit `6d1344f`; o bump
        // manual em SaveChanges foi substituído) e o conflito vira ConflictException (409)
        // no EfUnitOfWork — retryável pelo cliente/fila offline. Nota: o provider InMemory dos
        // testes de unidade NÃO exercita o xmin; o conflito real é coberto pelos
        // ConcurrencyIntegrationTests (Testcontainers/Postgres).
        var item = await _pantryRepository.GetByIdAsync(command.Id, cancellationToken);
        if (item == null || item.DeductQuantity(command.QuantityUsed) <= 0)
        {
            return;
        }

        _pantryRepository.Update(command.Id, item);
    }
}

public class DeletePantryItemCommandHandler : ICommandHandler<DeletePantryItemCommand>
{
    private readonly IRepository<PantryItem> _pantryRepository;

    public DeletePantryItemCommandHandler(IRepository<PantryItem> pantryRepository)
    {
        _pantryRepository = pantryRepository;
    }

    public async Task HandleAsync(DeletePantryItemCommand command, CancellationToken cancellationToken = default)
    {
        await _pantryRepository.DeleteAsync(command.Id, cancellationToken);
    }
}
