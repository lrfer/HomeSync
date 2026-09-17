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
        item.ProfileId = _userContext.GetRequiredActiveProfileId();
        item.CreatedByUserId = _userContext.UserId;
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
        var profileId = _userContext.GetRequiredActiveProfileId();
        var existing = await _pantryRepository.GetByIdAsync(command.Id, cancellationToken);

        // R22-B5: a checagem de dono vivia SÓ no controller (via GetPantryItemByIdQuery). Qualquer
        // caller novo — outro controller, um handler de evento, um job — escrevia em item de outra
        // família sem passar por ela. Autorização pertence ao domínio, como já é em Shopping.
        if (existing == null)
        {
            throw new Exceptions.NotFoundException("error.pantryItemNotFound");
        }
        if (existing.ProfileId != profileId)
        {
            throw new Exceptions.ForbiddenException("error.accessDeniedNotYourProfile");
        }

        var item = command.Item;
        item.ProfileId = profileId;
        item.UpdatedAt = DateTime.UtcNow;
        item.CreatedAt = existing.CreatedAt;
        // Autoria é de quem CRIOU: editar não transfere. O DTO não carrega o campo, então sem isto
        // o Map traz null e o item perde o autor a cada edição.
        item.CreatedByUserId = existing.CreatedByUserId;
        _pantryRepository.Update(command.Id, item);
    }
}

public class DeductPantryItemQuantityCommandHandler : ICommandHandler<DeductPantryItemQuantityCommand>
{
    private readonly IRepository<PantryItem> _pantryRepository;
    private readonly IUserContext _userContext;

    public DeductPantryItemQuantityCommandHandler(IRepository<PantryItem> pantryRepository, IUserContext userContext)
    {
        _pantryRepository = pantryRepository;
        _userContext = userContext;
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
        if (item == null)
        {
            return;
        }

        // R22-B2/B5: a checagem antiga era `item.DeductQuantity(...) <= 0` — ela MUTAVA a entidade
        // antes de decidir sair. Como o item vem rastreado do EF, o SaveChanges do UoW persistia
        // a mutação mesmo no caminho que "não salva" (UpdatedAt era gravado numa baixa de zero).
        // Agora decide ANTES de tocar no estado.
        var profileId = _userContext.GetRequiredActiveProfileId();
        if (item.ProfileId != profileId)
        {
            throw new Exceptions.ForbiddenException("error.accessDeniedNotYourProfile");
        }

        if (command.QuantityUsed <= 0 || item.Quantity <= 0)
        {
            return;
        }

        item.DeductQuantity(command.QuantityUsed);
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
