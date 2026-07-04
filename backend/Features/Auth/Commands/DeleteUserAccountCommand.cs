using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Features.Auth.Services;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace HomeSync.Api.Features.Auth.Commands;

public record DeleteUserAccountCommand(string UserId) : ICommand;

public class DeleteUserAccountCommandHandler : ICommandHandler<DeleteUserAccountCommand>
{
    private readonly IRepository<User> _userRepository;
    private readonly IRepository<Recipe> _recipeRepository;
    private readonly IRepository<PantryItem> _pantryRepository;
    private readonly IRepository<ShoppingItem> _shoppingRepository;
    private readonly IRepository<DietLog> _dietLogRepository;
    private readonly IRepository<Models.MealPlan> _mealPlanRepository;
    private readonly IRepository<UserProfile> _userProfileRepository;
    private readonly IRepository<FamilyAuditLog> _auditLogRepository;
    private readonly IRepository<RefreshToken> _refreshTokenRepository;
    private readonly IUserPermissionsCache _permissionsCache;
    private readonly IFamilyAdminTransferService _transferService;

    public DeleteUserAccountCommandHandler(
        IRepository<User> userRepository,
        IRepository<Recipe> recipeRepository,
        IRepository<PantryItem> pantryRepository,
        IRepository<ShoppingItem> shoppingRepository,
        IRepository<DietLog> dietLogRepository,
        IRepository<Models.MealPlan> mealPlanRepository,
        IRepository<UserProfile> userProfileRepository,
        IRepository<FamilyAuditLog> auditLogRepository,
        IRepository<RefreshToken> refreshTokenRepository,
        IUserPermissionsCache permissionsCache,
        IFamilyAdminTransferService transferService)
    {
        _userRepository = userRepository;
        _recipeRepository = recipeRepository;
        _pantryRepository = pantryRepository;
        _shoppingRepository = shoppingRepository;
        _dietLogRepository = dietLogRepository;
        _mealPlanRepository = mealPlanRepository;
        _userProfileRepository = userProfileRepository;
        _auditLogRepository = auditLogRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _permissionsCache = permissionsCache;
        _transferService = transferService;
    }

    public async Task HandleAsync(DeleteUserAccountCommand command, CancellationToken cancellationToken = default)
    {
        var user = await _userRepository.GetByIdAsync(command.UserId);
        if (user == null) return;

        // Se for FamilyAdmin, transferir o cargo antes de sair para não deixar a família sem gestão.
        // R17-B4: via serviço no MESMO escopo/UoW (era um SendAsync aninhado no bus).
        if (!string.IsNullOrEmpty(user.FamilyId) && user.Role == Roles.FamilyAdmin)
        {
            await _transferService.HandleAsync(command.UserId, user.FamilyId, cancellationToken);
        }

        // Deletar dados pessoais do usuário (ProfileId = userId — criados antes/fora de família)
        await _recipeRepository.DeleteManyAsync(r => r.ProfileId == command.UserId);
        await _pantryRepository.DeleteManyAsync(p => p.ProfileId == command.UserId);
        await _dietLogRepository.DeleteManyAsync(d => d.ProfileId == command.UserId);
        await _mealPlanRepository.DeleteManyAsync(m => m.ProfileId == command.UserId);

        // Itens de compra com ProfileId = userId (criados fora de família)
        await _shoppingRepository.DeleteManyAsync(s => s.ProfileId == command.UserId);

        // Remover logs de auditoria que referenciam este usuário
        await _auditLogRepository.DeleteManyAsync(l => l.UserId == command.UserId);

        // Revogar todos os refresh tokens do usuário
        await _refreshTokenRepository.DeleteManyAsync(rt => rt.UserId == command.UserId);

        // Deletar o usuário e limpar cache de permissões
        await _userRepository.DeleteAsync(command.UserId);
        await _permissionsCache.InvalidateAsync(command.UserId, cancellationToken);
    }
}
