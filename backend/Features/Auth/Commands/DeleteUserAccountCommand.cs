using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Features.Auth.Services;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;

namespace HomeSync.Api.Features.Auth.Commands;

public record DeleteUserAccountCommand(string UserId) : ICommand;

/// <summary>
/// Exclusão de conta (LGPD): apaga TUDO que tem o usuário como dono (ProfileId/OwnerId = UserId)
/// e anonimiza o que pertence à família mas carrega o nome dele (registros de compra que ele
/// finalizou). Antes ficavam para trás registros de compra, histórico de recompra, tags, perfis
/// e tokens de recuperação de senha.
/// </summary>
public class DeleteUserAccountCommandHandler : ICommandHandler<DeleteUserAccountCommand>
{
    private readonly IRepository<User> _userRepository;
    private readonly IRepository<Recipe> _recipeRepository;
    private readonly IRepository<PantryItem> _pantryRepository;
    private readonly IRepository<ShoppingItem> _shoppingRepository;
    private readonly IRepository<DietLog> _dietLogRepository;
    private readonly IRepository<Models.MealPlan> _mealPlanRepository;
    private readonly IRepository<WorkoutSplit> _workoutSplitRepository;
    private readonly IRepository<UserProfile> _userProfileRepository;
    private readonly IRepository<FamilyAuditLog> _auditLogRepository;
    private readonly IRepository<RefreshToken> _refreshTokenRepository;
    private readonly IRepository<PurchaseRecord> _purchaseRecordRepository;
    private readonly IRepository<PurchaseHistory> _purchaseHistoryRepository;
    private readonly IRepository<Tag> _tagRepository;
    private readonly IRepository<PasswordResetToken> _passwordResetTokenRepository;
    private readonly IUserPermissionsCache _permissionsCache;
    private readonly IFamilyAdminTransferService _transferService;
    private readonly IHouseholdDataMigrationService _dataMigration;

    public DeleteUserAccountCommandHandler(
        IRepository<User> userRepository,
        IRepository<Recipe> recipeRepository,
        IRepository<PantryItem> pantryRepository,
        IRepository<ShoppingItem> shoppingRepository,
        IRepository<DietLog> dietLogRepository,
        IRepository<Models.MealPlan> mealPlanRepository,
        IRepository<WorkoutSplit> workoutSplitRepository,
        IRepository<UserProfile> userProfileRepository,
        IRepository<FamilyAuditLog> auditLogRepository,
        IRepository<RefreshToken> refreshTokenRepository,
        IRepository<PurchaseRecord> purchaseRecordRepository,
        IRepository<PurchaseHistory> purchaseHistoryRepository,
        IRepository<Tag> tagRepository,
        IRepository<PasswordResetToken> passwordResetTokenRepository,
        IUserPermissionsCache permissionsCache,
        IFamilyAdminTransferService transferService,
        IHouseholdDataMigrationService dataMigration)
    {
        _userRepository = userRepository;
        _recipeRepository = recipeRepository;
        _pantryRepository = pantryRepository;
        _shoppingRepository = shoppingRepository;
        _dietLogRepository = dietLogRepository;
        _mealPlanRepository = mealPlanRepository;
        _workoutSplitRepository = workoutSplitRepository;
        _userProfileRepository = userProfileRepository;
        _auditLogRepository = auditLogRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _purchaseRecordRepository = purchaseRecordRepository;
        _purchaseHistoryRepository = purchaseHistoryRepository;
        _tagRepository = tagRepository;
        _passwordResetTokenRepository = passwordResetTokenRepository;
        _permissionsCache = permissionsCache;
        _transferService = transferService;
        _dataMigration = dataMigration;
    }

    public async Task HandleAsync(DeleteUserAccountCommand command, CancellationToken cancellationToken = default)
    {
        var userId = command.UserId;
        var user = await _userRepository.GetByIdAsync(userId, cancellationToken);
        if (user == null) return;

        // Se for FamilyAdmin, transferir o cargo antes de sair para não deixar a família sem gestão.
        // R17-B4: via serviço no MESMO escopo/UoW (era um SendAsync aninhado no bus).
        if (!string.IsNullOrEmpty(user.FamilyId) && user.Role == Roles.FamilyAdmin)
        {
            await _transferService.HandleAsync(userId, user.FamilyId, cancellationToken);
        }

        // === Ativos COMPARTILHADOS (patrimônio da casa) ===
        // R22: antes tudo com ProfileId == userId era APAGADO. Para quem entrou numa família
        // depois de já usar o app, isso significava perder em definitivo as receitas/despensa
        // criadas antes de entrar — que a essa altura já estavam invisíveis desde o join.
        // Agora: quem tem família transfere para ela; quem não tem, não há para quem transferir.
        if (!string.IsNullOrEmpty(user.FamilyId))
        {
            await _dataMigration.MigrateAsync(userId, user.FamilyId, cancellationToken);

            // A anonimização só existe para o que SOBREVIVE. Ela precisa ficar dentro deste ramo:
            // DeleteManyAsync apenas marca RemoveRange no change tracker (o SaveChanges vem depois),
            // então anonimizar no ramo "sem família" reconsultaria as MESMAS entidades rastreadas e
            // o Update as viraria de Deleted para Modified — ressuscitando o que acabou de ser
            // apagado. Foi exatamente o que o teste de integração de exclusão em cascata pegou.
            await AnonimizarAutoriaAsync(userId, cancellationToken);
        }
        else
        {
            await _recipeRepository.DeleteManyAsync(r => r.ProfileId == userId, cancellationToken);
            await _pantryRepository.DeleteManyAsync(p => p.ProfileId == userId, cancellationToken);
            await _shoppingRepository.DeleteManyAsync(s => s.ProfileId == userId, cancellationToken);
            await _purchaseRecordRepository.DeleteManyAsync(r => r.ProfileId == userId, cancellationToken);
            await _purchaseHistoryRepository.DeleteManyAsync(h => h.ProfileId == userId, cancellationToken);
            await _tagRepository.DeleteManyAsync(t => t.ProfileId == userId, cancellationToken);
        }

        // === Dados PESSOAIS (sempre apagados, com ou sem família) ===
        // Diário alimentar, plano de refeições e divisões de treino são dado pessoal: não viram patrimônio
        // da casa em hipótese alguma.
        await _dietLogRepository.DeleteManyAsync(d => d.ProfileId == userId, cancellationToken);
        await _mealPlanRepository.DeleteManyAsync(m => m.ProfileId == userId, cancellationToken);
        await _workoutSplitRepository.DeleteManyAsync(w => w.ProfileId == userId, cancellationToken);
        await _userProfileRepository.DeleteManyAsync(p => p.OwnerId == userId, cancellationToken);

        // Compras da FAMÍLIA que ele finalizou continuam existindo (são da família), mas sem o
        // nome dele.
        var familyRecords = await _purchaseRecordRepository.FindAsync(r => r.FinishedByUserId == userId, cancellationToken);
        foreach (var record in familyRecords)
        {
            record.FinishedByUserId = null;
            record.FinishedByUserName = null;
            _purchaseRecordRepository.Update(record.Id!, record);
        }

        // Rastros de identidade: auditoria, sessões e tokens de recuperação de senha.
        await _auditLogRepository.DeleteManyAsync(l => l.UserId == userId, cancellationToken);
        await _refreshTokenRepository.DeleteManyAsync(rt => rt.UserId == userId, cancellationToken);
        await _passwordResetTokenRepository.DeleteManyAsync(t => t.UserId == userId, cancellationToken);

        // Deletar o usuário e limpar cache de permissões
        await _userRepository.DeleteAsync(userId, cancellationToken);
        await _permissionsCache.InvalidateAsync(userId, cancellationToken);
    }

    /// <summary>
    /// Desliga o vínculo de autoria dos ativos que permanecem com a casa. Sem isto, excluir a
    /// conta deixaria o UserId da pessoa espalhado em receitas e itens de despensa — um
    /// identificador de quem pediu para ser esquecido.
    /// </summary>
    private async Task AnonimizarAutoriaAsync(string userId, CancellationToken cancellationToken)
    {
        foreach (var recipe in await _recipeRepository.FindAsync(r => r.CreatedByUserId == userId, cancellationToken))
        {
            recipe.CreatedByUserId = null;
            _recipeRepository.Update(recipe.Id!, recipe);
        }

        foreach (var item in await _pantryRepository.FindAsync(p => p.CreatedByUserId == userId, cancellationToken))
        {
            item.CreatedByUserId = null;
            _pantryRepository.Update(item.Id!, item);
        }

        foreach (var item in await _shoppingRepository.FindAsync(s => s.CreatedByUserId == userId, cancellationToken))
        {
            item.CreatedByUserId = null;
            _shoppingRepository.Update(item.Id!, item);
        }

        foreach (var tag in await _tagRepository.FindAsync(t => t.CreatedByUserId == userId, cancellationToken))
        {
            tag.CreatedByUserId = null;
            _tagRepository.Update(tag.Id!, tag);
        }
    }
}
