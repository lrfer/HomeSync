using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Features.Auth.Services;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;

namespace HomeSync.Api.Features.Auth.Commands;

/// <summary>Login com Google: recebe o ID token emitido pelo Google para o cliente.</summary>
public record GoogleSignInCommand(string IdToken) : ICommand<User>;

/// <summary>
/// Resolve o usuário de um ID token do Google — reencontra, vincula ou cria.
///
/// Decisões do dono do projeto (2026-09-18):
/// <list type="bullet">
///   <item><b>Vínculo automático</b> com a conta de senha de mesmo e-mail, SÓ se o Google atestar o
///         e-mail (<c>email_verified</c>). Sem essa exigência, qualquer um criaria uma conta Google
///         com o e-mail de outra pessoa (sem confirmar) e entraria na conta dela.</item>
///   <item><b>Sem TOTP</b> neste caminho: confia na autenticação do Google.</item>
/// </list>
/// </summary>
public class GoogleSignInCommandHandler : ICommandHandler<GoogleSignInCommand, User>
{
    private readonly IGoogleIdTokenValidator _validator;
    private readonly IRepository<User> _userRepository;
    private readonly IMediatorBus _mediator;

    public GoogleSignInCommandHandler(IGoogleIdTokenValidator validator, IRepository<User> userRepository, IMediatorBus mediator)
    {
        _validator = validator;
        _userRepository = userRepository;
        _mediator = mediator;
    }

    public async Task<User> HandleAsync(GoogleSignInCommand command, CancellationToken cancellationToken = default)
    {
        if (!_validator.IsEnabled)
            throw new Exceptions.ServiceUnavailableException("error.googleSsoNotConfigured");

        var identity = await _validator.ValidateAsync(command.IdToken)
            ?? throw new Exceptions.UnauthorizedException("error.invalidGoogleToken");

        if (!identity.EmailVerified)
            throw new Exceptions.UnauthorizedException("error.googleEmailNotVerified");

        // 1) Pelo sub: estável mesmo se o e-mail da conta Google mudar.
        var linked = await _userRepository.FindOneAsync(u => u.GoogleSubject == identity.Subject, cancellationToken);
        if (linked != null) return linked;

        // 2) Pelo e-mail: vincula a conta existente.
        var email = identity.Email.ToLowerInvariant().Trim();
        var existing = await _userRepository.FindOneAsync(u => u.Email.ToLower() == email, cancellationToken);
        if (existing != null)
        {
            // Já ligada a OUTRA conta Google (ex.: o e-mail foi reatribuído no Google Workspace).
            // Revincular em silêncio entregaria a conta a quem ficou com o e-mail.
            if (!string.IsNullOrEmpty(existing.GoogleSubject))
                throw new Exceptions.ConflictException("error.googleAccountMismatch");

            existing.GoogleSubject = identity.Subject;
            existing.PictureUrl ??= identity.PictureUrl;
            _userRepository.Update(existing.Id!, existing);
            return existing;
        }

        // 3) Primeira vez: cria sem senha local, pelas MESMAS regras do cadastro (papel, abas).
        return await _mediator.SendAsync(new CreateUserCommand(
            email, identity.Name ?? string.Empty, Password: null, FamilyCode: null,
            GoogleSubject: identity.Subject, PictureUrl: identity.PictureUrl), cancellationToken);
    }
}
