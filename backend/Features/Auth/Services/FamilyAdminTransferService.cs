using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;

namespace HomeSync.Api.Features.Auth.Services;

/// <summary>
/// Transfere o cargo de FamilyAdmin para o próximo membro elegível quando o admin atual
/// sai da família; se não restar ninguém, deleta a família e seus logs de auditoria.
/// Extraído do antigo <c>HandleFamilyAdminTransferCommand</c> (R17-B4) para poder ser
/// chamado DIRETAMENTE por outros handlers no MESMO escopo/UoW — evitando o despacho de
/// um comando aninhado pelo <c>MediatorBus</c> (que abriria sub-transação e faria
/// Clear/Flush no <c>ScopedDomainEventDispatcher</c> no meio do handler externo).
/// </summary>
public interface IFamilyAdminTransferService
{
    Task HandleAsync(string leavingUserId, string familyId, CancellationToken cancellationToken = default);
}

public class FamilyAdminTransferService : IFamilyAdminTransferService
{
    private readonly IRepository<User> _userRepository;
    private readonly IRepository<Family> _familyRepository;
    private readonly IRepository<FamilyAuditLog> _auditLogRepository;
    private readonly IUserPermissionsCache _permissionsCache;

    public FamilyAdminTransferService(
        IRepository<User> userRepository,
        IRepository<Family> familyRepository,
        IRepository<FamilyAuditLog> auditLogRepository,
        IUserPermissionsCache permissionsCache)
    {
        _userRepository = userRepository;
        _familyRepository = familyRepository;
        _auditLogRepository = auditLogRepository;
        _permissionsCache = permissionsCache;
    }

    public async Task HandleAsync(string leavingUserId, string familyId, CancellationToken cancellationToken = default)
    {
        // Obter membros restantes da família (excluindo o usuário que está saindo)
        var remainingMembers = await _userRepository.FindAsync(
            u => u.FamilyId == familyId && u.Id != leavingUserId);

        if (!remainingMembers.Any())
        {
            // Família ficou vazia — deletar família e seus logs de auditoria
            await _auditLogRepository.DeleteManyAsync(l => l.FamilyId == familyId);
            await _familyRepository.DeleteAsync(familyId);
            return;
        }

        // Verificar se já existe outro FamilyAdmin — nenhuma ação necessária
        bool hasOtherAdmin = remainingMembers.Any(m => m.Role == Roles.FamilyAdmin);
        if (hasOtherAdmin) return;

        // Promover o membro mais antigo (menor CreatedAt) para FamilyAdmin
        var nextAdmin = remainingMembers.OrderBy(m => m.CreatedAt).First();
        nextAdmin.Role = Roles.FamilyAdmin;
        if (nextAdmin.AllowedTabs == null)
        {
            nextAdmin.AllowedTabs = new List<string> { AllowedTabs.Recipes, AllowedTabs.Shopping, AllowedTabs.Pantry, AllowedTabs.Diet, AllowedTabs.Dashboard };
        }
        if (!nextAdmin.AllowedTabs.Contains(AllowedTabs.RemoveMember))
        {
            nextAdmin.AllowedTabs.Add(AllowedTabs.RemoveMember);
        }

        _userRepository.Update(nextAdmin.Id!, nextAdmin);
        await _permissionsCache.InvalidateAsync(nextAdmin.Id!, cancellationToken);
    }
}
