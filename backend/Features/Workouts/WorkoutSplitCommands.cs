using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Models;
using HomeSync.Api.Services;

namespace HomeSync.Api.Features.Workouts;

// --- Commands ---

public record CreateWorkoutSplitCommand(WorkoutSplit Split) : ICommand<WorkoutSplit>;

public record UpdateWorkoutSplitCommand(string Id, WorkoutSplit Split) : ICommand<WorkoutSplit>;

public record DeleteWorkoutSplitCommand(string Id) : ICommand;

/// <summary>Nova ordem da lista: TODOS os ids do usuário, do topo para baixo.</summary>
public record ReorderWorkoutSplitsCommand(IReadOnlyList<string> OrderedIds) : ICommand<List<WorkoutSplit>>;

// --- Handlers ---

public class CreateWorkoutSplitCommandHandler : ICommandHandler<CreateWorkoutSplitCommand, WorkoutSplit>
{
    /// <summary>Teto por usuário: a lista é carregada inteira e reordenada em bloco.</summary>
    public const int MaxSplitsPerUser = 50;

    private readonly IRepository<WorkoutSplit> _repository;
    private readonly IUserContext _userContext;

    public CreateWorkoutSplitCommandHandler(IRepository<WorkoutSplit> repository, IUserContext userContext)
    {
        _repository = repository;
        _userContext = userContext;
    }

    public async Task<WorkoutSplit> HandleAsync(CreateWorkoutSplitCommand command, CancellationToken cancellationToken = default)
    {
        var scopeId = _userContext.GetRequiredPersonalScopeId();
        var existing = await _repository.FindAsync(s => s.ProfileId == scopeId, cancellationToken);
        if (existing.Count >= MaxSplitsPerUser)
        {
            throw new Exceptions.BadRequestException("error.workoutSplitLimit");
        }

        // Como no Hevy, a divisão nova entra no topo e as demais descem uma posição.
        foreach (var other in existing)
        {
            other.Position++;
            _repository.Update(other.Id!, other);
        }

        var split = command.Split;
        split.Id = null; // id é sempre do servidor
        split.ProfileId = scopeId;
        split.Position = 0;
        split.CreatedAt = split.UpdatedAt = DateTime.UtcNow;
        split.EnsureRoutineIds();
        return await _repository.CreateAsync(split, cancellationToken);
    }
}

public class UpdateWorkoutSplitCommandHandler : ICommandHandler<UpdateWorkoutSplitCommand, WorkoutSplit>
{
    private readonly IRepository<WorkoutSplit> _repository;
    private readonly IUserContext _userContext;

    public UpdateWorkoutSplitCommandHandler(IRepository<WorkoutSplit> repository, IUserContext userContext)
    {
        _repository = repository;
        _userContext = userContext;
    }

    public async Task<WorkoutSplit> HandleAsync(UpdateWorkoutSplitCommand command, CancellationToken cancellationToken = default)
    {
        var existing = await WorkoutSplitAccess.GetOwnedAsync(_repository, _userContext, command.Id, cancellationToken);

        // Só o conteúdo muda. Dono, posição e criação vêm do banco: a posição só muda pelo
        // reorder, para uma tela desatualizada não desfazer a ordem feita em outro aparelho.
        existing.Title = command.Split.Title;
        existing.Notes = command.Split.Notes;
        existing.Routines = command.Split.Routines;
        existing.EnsureRoutineIds();
        existing.UpdatedAt = DateTime.UtcNow;
        _repository.Update(existing.Id!, existing);
        return existing;
    }
}

public class DeleteWorkoutSplitCommandHandler : ICommandHandler<DeleteWorkoutSplitCommand>
{
    private readonly IRepository<WorkoutSplit> _repository;
    private readonly IUserContext _userContext;

    public DeleteWorkoutSplitCommandHandler(IRepository<WorkoutSplit> repository, IUserContext userContext)
    {
        _repository = repository;
        _userContext = userContext;
    }

    public async Task HandleAsync(DeleteWorkoutSplitCommand command, CancellationToken cancellationToken = default)
    {
        var scopeId = _userContext.GetRequiredPersonalScopeId();
        var splits = await _repository.FindAsync(s => s.ProfileId == scopeId, cancellationToken);
        var target = splits.FirstOrDefault(s => s.Id == command.Id);
        if (target == null) return; // idempotente; divisão de outro usuário também cai aqui

        await _repository.DeleteAsync(target.Id!, cancellationToken);

        // Fecha o buraco na numeração para a lista continuar 0..n-1.
        var position = 0;
        foreach (var split in splits.Where(s => s.Id != target.Id).OrderBy(s => s.Position))
        {
            if (split.Position != position)
            {
                split.Position = position;
                _repository.Update(split.Id!, split);
            }
            position++;
        }
    }
}

public class ReorderWorkoutSplitsCommandHandler : ICommandHandler<ReorderWorkoutSplitsCommand, List<WorkoutSplit>>
{
    private readonly IRepository<WorkoutSplit> _repository;
    private readonly IUserContext _userContext;

    public ReorderWorkoutSplitsCommandHandler(IRepository<WorkoutSplit> repository, IUserContext userContext)
    {
        _repository = repository;
        _userContext = userContext;
    }

    public async Task<List<WorkoutSplit>> HandleAsync(ReorderWorkoutSplitsCommand command, CancellationToken cancellationToken = default)
    {
        var scopeId = _userContext.GetRequiredPersonalScopeId();
        var splits = await _repository.FindAsync(s => s.ProfileId == scopeId, cancellationToken);

        // A lista enviada tem que ser exatamente o conjunto atual — nem faltando (tela velha,
        // divisão criada em outro aparelho), nem sobrando, nem repetindo, nem id alheio.
        var ids = command.OrderedIds ?? Array.Empty<string>();
        if (ids.Count != splits.Count
            || ids.Distinct().Count() != ids.Count
            || !ids.All(id => splits.Any(s => s.Id == id)))
        {
            throw new Exceptions.BadRequestException("error.workoutSplitOrderMismatch");
        }

        var byId = splits.ToDictionary(s => s.Id!);
        for (var i = 0; i < ids.Count; i++)
        {
            var split = byId[ids[i]];
            if (split.Position != i)
            {
                split.Position = i;
                _repository.Update(split.Id!, split);
            }
        }
        return splits.OrderBy(s => s.Position).ToList();
    }
}

internal static class WorkoutSplitAccess
{
    /// <summary>
    /// Busca uma divisão do usuário atual. A de outro usuário responde como inexistente (404),
    /// não 403, para não confirmar que o id existe.
    /// </summary>
    public static async Task<WorkoutSplit> GetOwnedAsync(
        IRepository<WorkoutSplit> repository, IUserContext userContext, string id, CancellationToken cancellationToken)
    {
        var scopeId = userContext.GetRequiredPersonalScopeId();
        var split = await repository.GetByIdAsync(id, cancellationToken);
        if (split == null || split.ProfileId != scopeId)
        {
            throw new Exceptions.NotFoundException("error.workoutSplitNotFound");
        }
        return split;
    }
}
