using System.Linq.Expressions;
using FluentAssertions;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Exceptions;
using HomeSync.Api.Features.Auth.Commands;
using HomeSync.Api.Features.Auth.Services;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using Moq;

namespace HomeSync.Api.Tests.Features.Auth.Commands;

/// <summary>
/// Login com Google: reencontrar pelo sub, vincular por e-mail VERIFICADO, criar sem senha — e as
/// recusas que impedem tomar a conta de outra pessoa.
/// </summary>
public class GoogleSignInCommandHandlerTests
{
    private readonly Mock<IGoogleIdTokenValidator> _validator = new();
    private readonly Mock<IRepository<User>> _repo = new();
    private readonly Mock<IMediatorBus> _mediator = new();
    private readonly List<User> _users = new();
    private readonly GoogleSignInCommandHandler _sut;

    public GoogleSignInCommandHandlerTests()
    {
        _validator.SetupGet(v => v.IsEnabled).Returns(true);
        _repo.Setup(r => r.FindOneAsync(It.IsAny<Expression<Func<User, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Expression<Func<User, bool>> filtro, CancellationToken _) => _users.AsQueryable().FirstOrDefault(filtro));
        _mediator.Setup(m => m.SendAsync(It.IsAny<CreateUserCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ICommand<User> c, CancellationToken _) =>
            {
                var cmd = (CreateUserCommand)c;
                return new User { Id = "novo", Email = cmd.Email, GoogleSubject = cmd.GoogleSubject };
            });
        _sut = new GoogleSignInCommandHandler(_validator.Object, _repo.Object, _mediator.Object);
    }

    private void TokenValido(string sub = "sub-1", string email = "ana@gmail.com", bool verificado = true) =>
        _validator.Setup(v => v.ValidateAsync("tok"))
            .ReturnsAsync(new GoogleIdentity(sub, email, verificado, "Ana", "https://foto"));

    [Fact]
    public async Task NaoConfigurado_Responde503()
    {
        _validator.SetupGet(v => v.IsEnabled).Returns(false);

        var act = () => _sut.HandleAsync(new GoogleSignInCommand("tok"));

        await act.Should().ThrowAsync<ServiceUnavailableException>();
    }

    [Fact]
    public async Task TokenInvalido_Recusa()
    {
        _validator.Setup(v => v.ValidateAsync(It.IsAny<string>())).ReturnsAsync((GoogleIdentity?)null);

        var act = () => _sut.HandleAsync(new GoogleSignInCommand("tok"));

        await act.Should().ThrowAsync<UnauthorizedException>();
    }

    [Fact]
    public async Task EmailNaoVerificado_NaoVinculaContaExistente()
    {
        // Sem esta regra: alguém cria uma conta Google com o e-mail da vítima (sem confirmar) e entra.
        _users.Add(new User { Id = "vitima", Email = "ana@gmail.com", PasswordHash = "hash" });
        TokenValido(verificado: false);

        var act = () => _sut.HandleAsync(new GoogleSignInCommand("tok"));

        await act.Should().ThrowAsync<UnauthorizedException>();
        _users[0].GoogleSubject.Should().BeNull();
        _repo.Verify(r => r.Update(It.IsAny<string>(), It.IsAny<User>()), Times.Never);
    }

    [Fact]
    public async Task JaVinculado_ReencontraPeloSub_MesmoComEmailNovo()
    {
        _users.Add(new User { Id = "u1", Email = "antigo@gmail.com", GoogleSubject = "sub-1" });
        TokenValido(sub: "sub-1", email: "novo@gmail.com");

        var user = await _sut.HandleAsync(new GoogleSignInCommand("tok"));

        user.Id.Should().Be("u1");
        _mediator.Verify(m => m.SendAsync(It.IsAny<CreateUserCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ContaDeSenhaComMesmoEmail_VinculaEPreservaSenha()
    {
        _users.Add(new User { Id = "u1", Email = "ana@gmail.com", PasswordHash = "hash" });
        TokenValido(email: "ANA@gmail.com");

        var user = await _sut.HandleAsync(new GoogleSignInCommand("tok"));

        user.Id.Should().Be("u1");
        user.GoogleSubject.Should().Be("sub-1");
        user.PasswordHash.Should().Be("hash", "vincular o Google não tira a senha");
        user.PictureUrl.Should().Be("https://foto");
        _repo.Verify(r => r.Update("u1", user), Times.Once);
    }

    [Fact]
    public async Task EmailJaVinculadoAOutraContaGoogle_Recusa()
    {
        _users.Add(new User { Id = "u1", Email = "ana@gmail.com", GoogleSubject = "sub-antigo" });
        TokenValido(sub: "sub-intruso");

        var act = () => _sut.HandleAsync(new GoogleSignInCommand("tok"));

        await act.Should().ThrowAsync<ConflictException>();
        _users[0].GoogleSubject.Should().Be("sub-antigo");
    }

    [Fact]
    public async Task PrimeiroAcesso_CriaContaSemSenha_PelasRegrasDoCadastro()
    {
        TokenValido(email: "Nova@Gmail.com");

        var user = await _sut.HandleAsync(new GoogleSignInCommand("tok"));

        user.Id.Should().Be("novo");
        _mediator.Verify(m => m.SendAsync(
            It.Is<CreateUserCommand>(c => c.Email == "nova@gmail.com" && c.Password == null
                && c.GoogleSubject == "sub-1" && c.FamilyCode == null),
            It.IsAny<CancellationToken>()), Times.Once);
    }
}
