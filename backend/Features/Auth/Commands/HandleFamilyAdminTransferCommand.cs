using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Features.Auth.Services;

namespace HomeSync.Api.Features.Auth.Commands;

/// <summary>
/// Transfere o cargo de FamilyAdmin para outro membro da família quando o admin atual sai.
/// Se não houver outros membros, deleta a família e seus logs de auditoria.
/// </summary>
public record HandleFamilyAdminTransferCommand(string LeavingUserId, string FamilyId) : ICommand;

/// <summary>
/// Wrapper fino sobre <see cref="IFamilyAdminTransferService"/>. Ainda é despachado por
/// <c>DeleteUserAccountCommand</c>/<c>LeaveFamilyCommand</c>; a lógica vive no serviço (R17-B4)
/// para que possa ser chamada diretamente por outros handlers no mesmo escopo/UoW.
/// </summary>
public class HandleFamilyAdminTransferCommandHandler : ICommandHandler<HandleFamilyAdminTransferCommand>
{
    private readonly IFamilyAdminTransferService _transferService;

    public HandleFamilyAdminTransferCommandHandler(IFamilyAdminTransferService transferService)
    {
        _transferService = transferService;
    }

    public Task HandleAsync(HandleFamilyAdminTransferCommand command, CancellationToken cancellationToken = default)
        => _transferService.HandleAsync(command.LeavingUserId, command.FamilyId, cancellationToken);
}
