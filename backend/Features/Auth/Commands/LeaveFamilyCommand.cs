using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Features.Auth.Services;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;

namespace HomeSync.Api.Features.Auth.Commands;

public record LeaveFamilyCommand(string UserId) : ICommand<User>;

public class LeaveFamilyCommandHandler : ICommandHandler<LeaveFamilyCommand, User>
{
    private readonly IMediatorBus _mediator;
    private readonly IRepository<User> _userRepository;
    private readonly IUserPermissionsCache _permissionsCache;
    private readonly IFamilyAdminTransferService _transferService;

    public LeaveFamilyCommandHandler(
        IMediatorBus mediator,
        IRepository<User> userRepository,
        IUserPermissionsCache permissionsCache,
        IFamilyAdminTransferService transferService)
    {
        _mediator = mediator;
        _userRepository = userRepository;
        _permissionsCache = permissionsCache;
        _transferService = transferService;
    }

    public async Task<User> HandleAsync(LeaveFamilyCommand command, CancellationToken cancellationToken)
    {
        // QueryAsync é leitura (não abre transação) → sem aninhamento.
        var user = await _mediator.QueryAsync(new GetUserByIdQuery(command.UserId), cancellationToken);
        if (user == null)
        {
            throw new Exceptions.NotFoundException("error.userNotFound");
        }

        // R17-B4: transfere via serviço no MESMO escopo/UoW (era um SendAsync aninhado).
        if (!string.IsNullOrEmpty(user.FamilyId) && user.Role == Roles.FamilyAdmin)
        {
            await _transferService.HandleAsync(command.UserId, user.FamilyId, cancellationToken);
        }

        user.FamilyId = null;
        user.Role = Roles.Member;
        user.AllowedTabs = new List<string> { AllowedTabs.Recipes, AllowedTabs.Shopping, AllowedTabs.Pantry, AllowedTabs.Diet, AllowedTabs.Dashboard };

        // R17-B4: grava direto no repositório do mesmo escopo (era UpdateUserCommand pelo bus).
        _userRepository.Update(command.UserId, user);
        await _permissionsCache.InvalidateAsync(command.UserId, cancellationToken);

        return user;
    }
}
