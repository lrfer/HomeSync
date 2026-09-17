using FluentAssertions;
using HomeSync.Api.Features.Pantry;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Moq;

namespace HomeSync.Api.Tests.Features.Pantry.Queries;

public class GetPantryItemByIdQueryHandlerTests
{
    private readonly Mock<IRepository<PantryItem>> _repoMock = new();
    private readonly Mock<IUserContext> _contextMock = new();
    private readonly GetPantryItemByIdQueryHandler _sut;

    public GetPantryItemByIdQueryHandlerTests()
    {
        _sut = new GetPantryItemByIdQueryHandler(_repoMock.Object, _contextMock.Object);
    }

    [Fact]
    public async Task Handle_ItemDoMesmoPerfil_RetornaItem()
    {
        var profileId = "profile-abc";
        var item = new PantryItem { Id = "item-1", Name = "Arroz", ProfileId = profileId };

        _contextMock.Setup(c => c.ActiveProfileId).Returns(profileId);
        _repoMock.Setup(r => r.GetByIdAsync("item-1")).ReturnsAsync(item);

        var result = await _sut.HandleAsync(new GetPantryItemByIdQuery("item-1"));

        result.Should().NotBeNull();
        result!.Id.Should().Be("item-1");
    }

    [Fact]
    public async Task Handle_ItemDeOutroPerfil_LancaForbiddenException()
    {
        var item = new PantryItem { Id = "item-1", Name = "Leite", ProfileId = "outro-perfil" };

        _contextMock.Setup(c => c.ActiveProfileId).Returns("meu-perfil");
        _repoMock.Setup(r => r.GetByIdAsync("item-1")).ReturnsAsync(item);

        var act = async () => await _sut.HandleAsync(new GetPantryItemByIdQuery("item-1"));

        await act.Should().ThrowAsync<Exceptions.ForbiddenException>();
    }

    [Fact]
    public async Task Handle_ItemNaoEncontrado_RetornaNull()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-abc");
        _repoMock.Setup(r => r.GetByIdAsync(It.IsAny<string>())).ReturnsAsync((PantryItem?)null);

        var result = await _sut.HandleAsync(new GetPantryItemByIdQuery("id-inexistente"));

        result.Should().BeNull();
    }

    [Fact]
    /// <summary>
    /// R22-S16: estes dois testes garantiam o FAIL-OPEN — perfil ativo vazio/nulo devolvia item de
    /// qualquer família sem checagem. Escopo ausente agora é 403.
    /// </summary>
    public async Task Handle_ActiveProfileIdVazio_LancaForbidden()
    {
        var item = new PantryItem { Id = "item-1", Name = "Sal", ProfileId = "qualquer-perfil" };

        _contextMock.Setup(c => c.ActiveProfileId).Returns(string.Empty);
        _repoMock.Setup(r => r.GetByIdAsync("item-1")).ReturnsAsync(item);

        var act = async () => await _sut.HandleAsync(new GetPantryItemByIdQuery("item-1"));

        await act.Should().ThrowAsync<HomeSync.Api.Exceptions.ForbiddenException>();
    }

    [Fact]
    public async Task Handle_ActiveProfileIdNull_LancaForbidden()
    {
        var item = new PantryItem { Id = "item-1", Name = "Açúcar", ProfileId = "qualquer-perfil" };

        _contextMock.Setup(c => c.ActiveProfileId).Returns((string?)null!);
        _repoMock.Setup(r => r.GetByIdAsync("item-1")).ReturnsAsync(item);

        var act = async () => await _sut.HandleAsync(new GetPantryItemByIdQuery("item-1"));

        await act.Should().ThrowAsync<HomeSync.Api.Exceptions.ForbiddenException>();
    }
}
