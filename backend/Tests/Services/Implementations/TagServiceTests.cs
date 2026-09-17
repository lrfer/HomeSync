using System.Linq.Expressions;
using FluentAssertions;
using HomeSync.Api.Exceptions;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Moq;

namespace HomeSync.Api.Tests.Services.Implementations;

public class TagServiceTests
{
    private readonly Mock<IRepository<Tag>> _repoMock = new();
    private readonly TagService _sut;
    private readonly List<Tag> _stored = new();

    public TagServiceTests()
    {
        // O repositório falso responde às buscas a partir de `_stored`, avaliando o predicado
        // em memória — é o que permite exercitar o get-or-create de verdade.
        _repoMock
            .Setup(r => r.FindAsync(It.IsAny<Expression<Func<Tag, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Expression<Func<Tag, bool>> predicate, CancellationToken _) =>
                _stored.Where(predicate.Compile()).ToList());
        _repoMock
            .Setup(r => r.FindReadOnlyAsync(It.IsAny<Expression<Func<Tag, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Expression<Func<Tag, bool>> predicate, CancellationToken _) =>
                _stored.Where(predicate.Compile()).ToList());
        _repoMock
            .Setup(r => r.CreateAsync(It.IsAny<Tag>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Tag t, CancellationToken _) => { _stored.Add(t); return t; });
        _repoMock
            .Setup(r => r.GetByIdReadOnlyAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string id, CancellationToken _) => _stored.FirstOrDefault(t => t.Id == id));

        var userContextMock = new Mock<HomeSync.Api.Services.IUserContext>();
        userContextMock.Setup(u => u.UserId).Returns("user-1");
        _sut = new TagService(_repoMock.Object, userContextMock.Object);
    }

    [Fact]
    public async Task ResolvePath_CaminhoVazio_DevolveGeral()
    {
        var tag = await _sut.ResolvePathAsync(null, "profile-1");

        tag.Name.Should().Be(Tag.DefaultName);
        tag.ParentId.Should().BeNull();
    }

    [Fact]
    public async Task ResolvePath_CriaOsDoisNiveis()
    {
        var folha = await _sut.ResolvePathAsync("mercado/carne", "profile-1");

        folha.Name.Should().Be("carne");
        folha.ParentId.Should().NotBeNull();
        _stored.Should().HaveCount(2);
        _stored.Single(t => t.Id == folha.ParentId).Name.Should().Be("mercado");
    }

    [Fact]
    public async Task ResolvePath_TresNiveis_Recusado()
    {
        var act = () => _sut.ResolvePathAsync("a/b/c", "profile-1");

        await act.Should().ThrowAsync<BadRequestException>();
    }

    [Fact]
    public async Task ResolvePath_MesmoNomeOutraCaixa_ReusaATagExistente()
    {
        var primeira = await _sut.ResolvePathAsync("Mercado/Carne", "profile-1");
        var segunda = await _sut.ResolvePathAsync("MERCADO/carne", "profile-1");

        segunda.Id.Should().Be(primeira.Id);
        _stored.Should().HaveCount(2); // D5: uma principal e uma subtag, não quatro
    }

    [Fact]
    public async Task ResolvePath_MesmaSubtagEmPaisDiferentes_Coexistem()
    {
        var mercadoCarne = await _sut.ResolvePathAsync("mercado/carne", "profile-1");
        var acougueCarne = await _sut.ResolvePathAsync("açougue/carne", "profile-1");

        acougueCarne.Id.Should().NotBe(mercadoCarne.Id);
        acougueCarne.ParentId.Should().NotBe(mercadoCarne.ParentId);
    }

    [Fact]
    public async Task ResolvePath_PerfisDiferentes_NaoCompartilhamTag()
    {
        var doPerfil1 = await _sut.ResolvePathAsync("mercado", "profile-1");
        var doPerfil2 = await _sut.ResolvePathAsync("mercado", "profile-2");

        doPerfil2.Id.Should().NotBe(doPerfil1.Id);
    }

    [Fact]
    public async Task EnsureDefaultTag_ChamadaDuasVezes_NaoDuplicaGeral()
    {
        var primeira = await _sut.EnsureDefaultTagAsync("profile-1");
        var segunda = await _sut.EnsureDefaultTagAsync("profile-1");

        segunda.Id.Should().Be(primeira.Id);
        _stored.Should().ContainSingle();
    }

    [Fact]
    public async Task ExpandScope_Principal_IncluiAsSubtags()
    {
        var folha = await _sut.ResolvePathAsync("mercado/carne", "profile-1");
        var principalId = folha.ParentId!;

        var ids = await _sut.ExpandScopeAsync(principalId);

        ids.Should().BeEquivalentTo(new[] { principalId, folha.Id! });
    }

    [Fact]
    public async Task ExpandScope_Subtag_SoElaMesma()
    {
        var folha = await _sut.ResolvePathAsync("mercado/carne", "profile-1");

        var ids = await _sut.ExpandScopeAsync(folha.Id!);

        ids.Should().BeEquivalentTo(new[] { folha.Id! });
    }

    [Fact]
    public async Task EnsureValidParent_PaiQueJaEhSubtag_Recusado()
    {
        var folha = await _sut.ResolvePathAsync("mercado/carne", "profile-1");

        var act = () => _sut.EnsureValidParentAsync(folha.Id!, "profile-1", TagScopes.Shopping);

        // Aceitar uma subtag como pai criaria o 3º nível (D2).
        await act.Should().ThrowAsync<BadRequestException>();
    }

    [Fact]
    public async Task EnsureValidParent_TagDeOutroPerfil_Recusado()
    {
        var deOutro = await _sut.ResolvePathAsync("mercado", "profile-2");

        var act = () => _sut.EnsureValidParentAsync(deOutro.Id!, "profile-1", TagScopes.Shopping);

        await act.Should().ThrowAsync<ForbiddenException>();
    }

    [Fact]
    public async Task ResolvePath_NomeComEspacos_EhAparado()
    {
        var tag = await _sut.ResolvePathAsync("  mercado  /  carne  ", "profile-1");

        tag.Name.Should().Be("carne");
        _stored.Single(t => t.ParentId == null).Name.Should().Be("mercado");
    }
}
