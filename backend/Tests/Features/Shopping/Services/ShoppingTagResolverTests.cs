using FluentAssertions;
using HomeSync.Api.Exceptions;
using HomeSync.Api.Features.Shopping.Services;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Moq;

namespace HomeSync.Api.Tests.Features.Shopping.Services;

public class ShoppingTagResolverTests
{
    private readonly Mock<IRepository<Tag>> _tagsMock = new();
    private readonly Mock<ITagService> _tagServiceMock = new();
    private readonly Mock<IUserContext> _contextMock = new();
    private readonly ShoppingTagResolver _sut;

    public ShoppingTagResolverTests()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _sut = new ShoppingTagResolver(_tagsMock.Object, _tagServiceMock.Object, _contextMock.Object);
    }

    private void GivenTag(Tag tag) =>
        _tagsMock.Setup(r => r.GetByIdReadOnlyAsync(tag.Id!, It.IsAny<CancellationToken>())).ReturnsAsync(tag);

    [Fact]
    public async Task TagIdDoProprioPerfil_EhAceito()
    {
        GivenTag(new Tag { Id = "tag-1", ProfileId = "profile-1", Scope = TagScopes.Shopping, Name = "Mercado" });

        var result = await _sut.ResolveForItemAsync("tag-1", null);

        result.Should().Be("tag-1");
    }

    [Fact]
    public async Task TagIdDeOutroPerfil_EhRecusado()
    {
        GivenTag(new Tag { Id = "tag-alheia", ProfileId = "profile-2", Scope = TagScopes.Shopping, Name = "Mercado" });

        var act = () => _sut.ResolveForItemAsync("tag-alheia", null);

        // IDOR: sem esta checagem, um TagId forjado no payload plantaria o item na árvore de
        // outra família.
        await act.Should().ThrowAsync<ForbiddenException>();
    }

    [Fact]
    public async Task TagIdDeOutroEscopo_EhRecusado()
    {
        GivenTag(new Tag { Id = "tag-receita", ProfileId = "profile-1", Scope = TagScopes.Recipe, Name = "Doces" });

        var act = () => _sut.ResolveForItemAsync("tag-receita", null);

        await act.Should().ThrowAsync<ForbiddenException>();
    }

    [Fact]
    public async Task TagIdInexistente_EhRecusado()
    {
        _tagsMock.Setup(r => r.GetByIdReadOnlyAsync("sumiu", It.IsAny<CancellationToken>())).ReturnsAsync((Tag?)null);

        var act = () => _sut.ResolveForItemAsync("sumiu", null);

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task SemTagId_ResolvePeloCaminho()
    {
        _tagServiceMock
            .Setup(s => s.ResolvePathAsync("mercado/carne", "profile-1", TagScopes.Shopping, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Tag { Id = "tag-nova", Name = "carne" });

        var result = await _sut.ResolveForItemAsync(null, "mercado/carne");

        result.Should().Be("tag-nova");
    }

    [Fact]
    public async Task SemTagIdNemCaminho_CaiNaGeral()
    {
        _tagServiceMock
            .Setup(s => s.ResolvePathAsync(null, "profile-1", TagScopes.Shopping, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Tag { Id = "tag-geral", Name = Tag.DefaultName });

        var result = await _sut.ResolveForItemAsync(null, null);

        result.Should().Be("tag-geral");
    }
}
