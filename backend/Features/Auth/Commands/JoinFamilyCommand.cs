using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Features.Auth.Services;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;

namespace HomeSync.Api.Features.Auth.Commands;

public record JoinFamilyCommand(string UserId, string Code) : ICommand<bool>;

public class JoinFamilyCommandHandler : ICommandHandler<JoinFamilyCommand, bool>
{
    private readonly IRepository<Family> _familyRepository;
    private readonly IRepository<User> _userRepository;
    private readonly IFamilyAdminTransferService _transferService;
    private readonly IHouseholdDataMigrationService _dataMigration;

    public JoinFamilyCommandHandler(
        IRepository<Family> familyRepository,
        IRepository<User> userRepository,
        IFamilyAdminTransferService transferService,
        IHouseholdDataMigrationService dataMigration)
    {
        _familyRepository = familyRepository;
        _userRepository = userRepository;
        _transferService = transferService;
        _dataMigration = dataMigration;
    }

    public async Task<bool> HandleAsync(JoinFamilyCommand command, CancellationToken cancellationToken = default)
    {
        var codeClean = command.Code.ToUpperInvariant().Trim();
        var family = await _familyRepository.FindOneAsync(f => f.FamilyCode == codeClean);
        if (family == null) return false;

        var user = await _userRepository.GetByIdAsync(command.UserId);
        if (user == null) return false;

        // Já está nesta família: nada a fazer (e não rebaixa o admin para membro).
        if (user.FamilyId == family.Id) return true;

        // Trocar de família = sair da anterior. Se era o admin de lá, a família antiga ficava
        // sem administrador (só LeaveFamily fazia a transferência).
        if (!string.IsNullOrEmpty(user.FamilyId) && user.Role == Roles.FamilyAdmin)
        {
            await _transferService.HandleAsync(user.Id!, user.FamilyId, cancellationToken);
        }

        // R22: o ProfileId dos dados é FamilyId ?? UserId, então entrar numa família MUDA o escopo
        // de leitura. Sem migrar, tudo que a pessoa criou sozinha antes vira órfão invisível — e
        // depois era apagado de vez na exclusão da conta. Os ativos compartilhados acompanham.
        var previousProfileId = string.IsNullOrEmpty(user.FamilyId) ? user.Id! : user.FamilyId;

        user.FamilyId = family.Id;
        if (user.Role != Roles.SystemAdmin)
        {
            user.Role = Roles.Member;
        }
        _userRepository.Update(command.UserId, user);

        // Só migra o que era PESSOAL (perfil solo). Dado de uma família anterior pertence
        // àquela família e fica lá.
        if (previousProfileId == user.Id)
        {
            await _dataMigration.MigrateAsync(previousProfileId, family.Id!, cancellationToken);
        }

        return true;
    }
}
