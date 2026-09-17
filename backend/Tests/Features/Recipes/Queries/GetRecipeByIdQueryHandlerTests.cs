using FluentAssertions;
using HomeSync.Api.Features.Recipes;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Moq;

namespace HomeSync.Api.Tests.Features.Recipes.Queries;

public class GetRecipeByIdQueryHandlerTests
{
    private readonly Mock<IRecipeRepository> _repoMock = new();
    private readonly Mock<IUserContext> _contextMock = new();
    private readonly GetRecipeByIdQueryHandler _sut;

    public GetRecipeByIdQueryHandlerTests()
    {
        _sut = new GetRecipeByIdQueryHandler(_repoMock.Object, _contextMock.Object);
    }

    [Fact]
    public async Task Handle_ReceitaDoMesmoPerfil_Retorna()
    {
        var profileId = "profile-abc";
        var recipe = new Recipe { Id = "r-1", Title = "Bolo", ProfileId = profileId };

        _contextMock.Setup(c => c.ActiveProfileId).Returns(profileId);
        _repoMock.Setup(r => r.GetByIdAsync("r-1")).ReturnsAsync(recipe);

        var result = await _sut.HandleAsync(new GetRecipeByIdQuery("r-1"));

        result.Should().NotBeNull();
        result!.Title.Should().Be("Bolo");
    }

    [Fact]
    public async Task Handle_ReceitaDeOutroPerfil_LancaForbiddenException()
    {
        var recipe = new Recipe { Id = "r-1", Title = "Sopa", ProfileId = "outro-perfil" };

        _contextMock.Setup(c => c.ActiveProfileId).Returns("meu-perfil");
        _repoMock.Setup(r => r.GetByIdAsync("r-1")).ReturnsAsync(recipe);

        var act = async () => await _sut.HandleAsync(new GetRecipeByIdQuery("r-1"));

        await act.Should().ThrowAsync<Exceptions.ForbiddenException>();
    }

    [Fact]
    public async Task Handle_ReceitaNaoEncontrada_RetornaNull()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-abc");
        _repoMock.Setup(r => r.GetByIdAsync(It.IsAny<string>())).ReturnsAsync((Recipe?)null);

        var result = await _sut.HandleAsync(new GetRecipeByIdQuery("id-inexistente"));

        result.Should().BeNull();
    }

    [Fact]
    /// <summary>
    /// R22-S16: garantia o FAIL-OPEN — perfil ativo vazio devolvia receita de qualquer família.
    /// </summary>
    public async Task Handle_ActiveProfileIdVazio_LancaForbidden()
    {
        var recipe = new Recipe { Id = "r-1", Title = "Risoto", ProfileId = "qualquer-perfil" };

        _contextMock.Setup(c => c.ActiveProfileId).Returns(string.Empty);
        _repoMock.Setup(r => r.GetByIdAsync("r-1")).ReturnsAsync(recipe);

        var act = async () => await _sut.HandleAsync(new GetRecipeByIdQuery("r-1"));

        await act.Should().ThrowAsync<HomeSync.Api.Exceptions.ForbiddenException>();
    }
}
