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
        await _pantryRepository.CreateAsync(item);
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
        await _pantryRepository.UpdateAsync(command.Id, item);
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
        const int maxAttempts = 5;
        for (int attempt = 1; attempt <= maxAttempts; attempt++)
        {
            var item = await _pantryRepository.GetByIdAsync(command.Id);
            if (item == null)
            {
                return;
            }

            var deduct = item.DeductQuantity(command.QuantityUsed);
            if (deduct <= 0)
            {
                return;
            }

            try
            {
                await _pantryRepository.UpdateAsync(command.Id, item);
                return;
            }
            catch (InvalidOperationException)
            {
                if (attempt == maxAttempts)
                {
                    throw new Exceptions.ConflictException("Não foi possível atualizar o item da despensa devido a conflitos de concorrência.");
                }
            }
        }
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
        await _pantryRepository.DeleteAsync(command.Id);
    }
}
