using System.Security.Claims;
using FluentAssertions;
using HomeSync.Api.Architecture.Security;
using HomeSync.Api.Controllers;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Features.Auth.Commands;
using HomeSync.Api.Features.Diet;
using HomeSync.Api.Features.Pantry;
using HomeSync.Api.Features.Recipes;
using HomeSync.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Moq;

namespace HomeSync.Api.Tests.Controllers;

/// <summary>
/// R23-C2: o seed exige login e popula o PRÓPRIO perfil de quem chama. A versão anterior era
/// anônima, dava 403 quando usada sozinha e, quando funcionava, criava um UserProfile com
/// OwnerId nulo — visível para todas as famílias.
/// </summary>
public class SeedControllerTests : ControllerTestBase
{
    private SeedController Criar(bool allowSelfSeed, string role)
    {
        var controller = new SeedController(
            MediatorMock.Object,
            Options.Create(new DevAuthOptions { AllowSelfSeed = allowSelfSeed }));

        var principal = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "user-1"),
            new Claim(ClaimTypes.Role, role),
        }, "Test"));
        SetupControllerContext(controller, principal);
        return controller;
    }

    private void BancoVazio()
    {
        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetPantryItemsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<PantryItem>());
        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetAllRecipesQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PagedResult<Recipe>());
        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetDietLogByDateQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((DietLog?)null);
    }

    [Fact]
    public async Task SemFlag_UsuarioComum_Forbidden_ENaoEscreveNada()
    {
        var sut = Criar(allowSelfSeed: false, Roles.Member);

        var act = () => sut.Seed();

        await act.Should().ThrowAsync<Exceptions.ForbiddenException>();
        MediatorMock.Verify(m => m.SendAsync(It.IsAny<CreatePantryItemCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SemFlag_SystemAdmin_Popula()
    {
        BancoVazio();
        var sut = Criar(allowSelfSeed: false, Roles.SystemAdmin);

        var result = await sut.Seed();

        result.Should().BeOfType<OkObjectResult>();
        MediatorMock.Verify(m => m.SendAsync(It.IsAny<CreatePantryItemCommand>(), It.IsAny<CancellationToken>()), Times.AtLeastOnce);
    }

    [Fact]
    public async Task ComFlag_UsuarioComum_PopulaOProprioPerfil_SemCriarPerfilSemDono()
    {
        BancoVazio();
        var sut = Criar(allowSelfSeed: true, Roles.Member);

        var result = await sut.Seed();

        result.Should().BeOfType<OkObjectResult>();
        MediatorMock.Verify(m => m.SendAsync(It.IsAny<CreatePantryItemCommand>(), It.IsAny<CancellationToken>()), Times.AtLeastOnce);
        // A regressão: o seed antigo criava um UserProfile que nascia com OwnerId nulo.
        MediatorMock.Verify(m => m.SendAsync(It.IsAny<CreateProfileCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ComFlag_ItensNaoCarimbamPerfilProprio_DeixamParaOHandler()
    {
        // O handler de criação carimba o perfil ativo a partir do contexto. Um ProfileId vindo
        // do seed seria sobrescrito — e sugeriria que o seed escolhe onde gravar, o que não faz.
        BancoVazio();
        var sut = Criar(allowSelfSeed: true, Roles.Member);
        var criados = new List<PantryItem>();
        MediatorMock.Setup(m => m.SendAsync(It.IsAny<CreatePantryItemCommand>(), It.IsAny<CancellationToken>()))
            .Callback<HomeSync.Api.Architecture.CQRS.ICommand<PantryItem>, CancellationToken>((c, _) => criados.Add(((CreatePantryItemCommand)c).Item))
            .ReturnsAsync((HomeSync.Api.Architecture.CQRS.ICommand<PantryItem> c, CancellationToken _) => ((CreatePantryItemCommand)c).Item);

        await sut.Seed();

        criados.Should().NotBeEmpty().And.OnlyContain(i => i.ProfileId == null);
    }
}
