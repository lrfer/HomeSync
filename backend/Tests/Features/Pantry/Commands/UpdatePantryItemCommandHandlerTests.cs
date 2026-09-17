using FluentAssertions;
using HomeSync.Api.Exceptions;
using HomeSync.Api.Features.Pantry;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Moq;

namespace HomeSync.Api.Tests.Features.Pantry.Commands;

public class UpdatePantryItemCommandHandlerTests
{
    private const string PerfilAtivo = "profile-1";

    private readonly Mock<IRepository<PantryItem>> _repoMock = new();
    private readonly Mock<IUserContext> _contextMock = new();
    private readonly UpdatePantryItemCommandHandler _sut;

    public UpdatePantryItemCommandHandlerTests()
    {
        _repoMock.Setup(r => r.Update(It.IsAny<string>(), It.IsAny<PantryItem>()));
        _contextMock.Setup(c => c.ActiveProfileId).Returns(PerfilAtivo);
        _sut = new UpdatePantryItemCommandHandler(_repoMock.Object, _contextMock.Object);
    }

    /// <summary>
    /// R22-B5: o handler passou a carregar e validar o item existente por conta própria. Os testes
    /// abaixo precisam de um item pré-existente DO MESMO perfil — antes o handler nem consultava
    /// o repositório quando o caller não tinha pré-validado.
    /// </summary>
    private void ExisteItem(string id, DateTime? createdAt = null, string profileId = PerfilAtivo)
    {
        _repoMock
            .Setup(r => r.GetByIdAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PantryItem
            {
                Id = id,
                Name = "Existente",
                ProfileId = profileId,
                CreatedAt = createdAt ?? DateTime.UtcNow
            });
    }

    [Fact]
    public async Task Handle_DefineProfileIdDoContexto()
    {
        ExisteItem("item-1");
        var item = new PantryItem { Name = "Sal" };

        await _sut.HandleAsync(new UpdatePantryItemCommand("item-1", item));

        item.ProfileId.Should().Be(PerfilAtivo);
    }

    [Fact]
    public async Task Handle_DefineUpdatedAtComoUtcNow()
    {
        ExisteItem("item-1");
        var item = new PantryItem { Name = "Feijão" };
        var antes = DateTime.UtcNow;

        await _sut.HandleAsync(new UpdatePantryItemCommand("item-1", item));

        item.UpdatedAt.Should().BeOnOrAfter(antes).And.BeOnOrBefore(DateTime.UtcNow);
    }

    [Fact]
    public async Task Handle_ChamaUpdateAsyncComIdCorreto()
    {
        ExisteItem("item-xyz");
        var item = new PantryItem { Name = "Óleo" };

        await _sut.HandleAsync(new UpdatePantryItemCommand("item-xyz", item));

        _repoMock.Verify(r => r.Update("item-xyz", item), Times.Once);
    }

    [Fact]
    public async Task Handle_DevePreservarCreatedAtExistente()
    {
        var dataCriacao = new DateTime(2025, 01, 01, 10, 0, 0, DateTimeKind.Utc);
        ExisteItem("item-xyz", dataCriacao);

        var item = new PantryItem { Name = "Óleo", CreatedAt = default };

        await _sut.HandleAsync(new UpdatePantryItemCommand("item-xyz", item));

        item.CreatedAt.Should().Be(dataCriacao);
    }

    /// <summary>R22-B5: escrita em item de outra família agora para no domínio, não no controller.</summary>
    [Fact]
    public async Task Handle_ItemDeOutroPerfil_LancaForbidden()
    {
        ExisteItem("item-xyz", profileId: "outra-familia");
        var item = new PantryItem { Name = "Óleo" };

        var act = async () => await _sut.HandleAsync(new UpdatePantryItemCommand("item-xyz", item));

        await act.Should().ThrowAsync<ForbiddenException>();
        _repoMock.Verify(r => r.Update(It.IsAny<string>(), It.IsAny<PantryItem>()), Times.Never);
    }

    [Fact]
    public async Task Handle_ItemInexistente_LancaNotFound()
    {
        var item = new PantryItem { Name = "Óleo" };

        var act = async () => await _sut.HandleAsync(new UpdatePantryItemCommand("nao-existe", item));

        await act.Should().ThrowAsync<NotFoundException>();
    }
}
