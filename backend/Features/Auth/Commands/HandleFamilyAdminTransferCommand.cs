using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.Services;
using Microsoft.Extensions.Caching.Distributed;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace HomeSync.Api.Features.Auth.Commands;

/// <summary>
/// Transfere o cargo de FamilyAdmin para outro membro da família quando o admin atual sai.
/// Se não houver outros membros, deleta a família e seus logs de auditoria.
/// </summary>
public record HandleFamilyAdminTransferCommand(string LeavingUserId, string FamilyId) : ICommand;

/// <summary>
/// Transfere o cargo de FamilyAdmin para o próximo membro elegível quando o admin atual sai da família.
/// Se não restar nenhum membro, deleta a família e seus logs de auditoria.
/// </summary>
public class HandleFamilyAdminTransferCommandHandler : ICommandHandler<HandleFamilyAdminTransferCommand>
{
    private readonly IRepository<User> _userRepository;
    private readonly IRepository<Family> _familyRepository;
    private readonly IRepository<FamilyAuditLog> _auditLogRepository;
    private readonly IDistributedCache _distributedCache;

    public HandleFamilyAdminTransferCommandHandler(
        IRepository<User> userRepository,
        IRepository<Family> familyRepository,
        IRepository<FamilyAuditLog> auditLogRepository,
        IDistributedCache distributedCache)
    {
        _userRepository = userRepository;
        _familyRepository = familyRepository;
        _auditLogRepository = auditLogRepository;
        _distributedCache = distributedCache;
    }

    public async Task HandleAsync(HandleFamilyAdminTransferCommand command, CancellationToken cancellationToken = default)
    {
        // Obter membros restantes da família (excluindo o usuário que está saindo)
        var remainingMembers = await _userRepository.FindAsync(
            u => u.FamilyId == command.FamilyId && u.Id != command.LeavingUserId);

        if (!remainingMembers.Any())
        {
            // Família ficou vazia — deletar família e seus logs de auditoria
            await _auditLogRepository.DeleteManyAsync(l => l.FamilyId == command.FamilyId);
            await _familyRepository.DeleteAsync(command.FamilyId);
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

        await _userRepository.UpdateAsync(nextAdmin.Id!, nextAdmin);
        await _distributedCache.RemoveAsync(CacheKeys.GetUserPermissionsKey(nextAdmin.Id!));
    }
}
