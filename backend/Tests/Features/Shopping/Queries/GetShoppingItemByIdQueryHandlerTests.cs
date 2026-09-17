using FluentAssertions;
using HomeSync.Api.Features.Shopping;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Moq;

namespace HomeSync.Api.Tests.Features.Shopping.Queries;

public class GetShoppingItemByIdQueryHandlerTests
{
    private readonly Mock<IRepository<ShoppingItem>> _repoMock = new();
    private readonly Mock<IUserContext> _contextMock = new();
    private readonly GetShoppingItemByIdQueryHandler _sut;

    public GetShoppingItemByIdQueryHandlerTests()
    {
        _sut = new GetShoppingItemByIdQueryHandler(_repoMock.Object, _contextMock.Object);
    }

    [Fact]
    public async Task Handle_ItemDoMesmoPerfil_Retorna()
    {
        var profileId = "profile-abc";
        var item = new ShoppingItem { Id = "s-1", Name = "Pão", ProfileId = profileId };

        _contextMock.Setup(c => c.ActiveProfileId).Returns(profileId);
        _repoMock.Setup(r => r.GetByIdAsync("s-1")).ReturnsAsync(item);

        var result = await _sut.HandleAsync(new GetShoppingItemByIdQuery("s-1"));

        result.Should().NotBeNull();
        result!.Name.Should().Be("Pão");
    }

    [Fact]
    public async Task Handle_ItemDeOutroPerfil_LancaForbiddenException()
    {
        var item = new ShoppingItem { Id = "s-1", Name = "Leite", ProfileId = "outro-perfil" };

        _contextMock.Setup(c => c.ActiveProfileId).Returns("meu-perfil");
        _repoMock.Setup(r => r.GetByIdAsync("s-1")).ReturnsAsync(item);

        var act = async () => await _sut.HandleAsync(new GetShoppingItemByIdQuery("s-1"));

        await act.Should().ThrowAsync<Exceptions.ForbiddenException>();
    }

    [Fact]
    public async Task Handle_ItemNaoEncontrado_RetornaNull()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-abc");
        _repoMock.Setup(r => r.GetByIdAsync(It.IsAny<string>())).ReturnsAsync((ShoppingItem?)null);

        var result = await _sut.HandleAsync(new GetShoppingItemByIdQuery("id-inexistente"));

        result.Should().BeNull();
    }

    /// <summary>
    /// R22-S16: este teste garantia o comportamento FAIL-OPEN — sem perfil ativo, o item de
    /// qualquer família era devolvido sem checagem de dono. Era a vulnerabilidade documentada como
    /// contrato. Agora escopo ausente é falha, não curinga.
    /// </summary>
    [Fact]
    public async Task Handle_SemActiveProfileId_LancaForbidden()
    {
        var item = new ShoppingItem { Id = "s-1", Name = "Manteiga", ProfileId = "qualquer-perfil" };

        _contextMock.Setup(c => c.ActiveProfileId).Returns(string.Empty);
        _repoMock.Setup(r => r.GetByIdAsync("s-1")).ReturnsAsync(item);

        var act = async () => await _sut.HandleAsync(new GetShoppingItemByIdQuery("s-1"));

        await act.Should().ThrowAsync<HomeSync.Api.Exceptions.ForbiddenException>();
    }
}
