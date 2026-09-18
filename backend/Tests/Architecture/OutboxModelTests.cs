using FluentAssertions;
using HomeSync.Api.Architecture.Events;
using HomeSync.Api.Repositories;
using Microsoft.EntityFrameworkCore;

namespace HomeSync.Api.Tests.Architecture;

/// <summary>
/// Guarda o mapeamento do outbox sem precisar de banco (só o modelo do EF com o provider Npgsql).
/// </summary>
public class OutboxModelTests
{
    private static AppDbContext CriarContexto() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=model-only")
            .Options);

    [Fact]
    public void LastError_NaoHerdaOVarchar255DaConvencaoGlobal()
    {
        // O processador grava a exceção com stack trace (até 4000 caracteres). Com varchar(255)
        // o UPDATE da falha estourava, Attempts nunca subia e a mensagem nunca virava dead-letter.
        using var context = CriarContexto();
        var property = context.Model.FindEntityType(typeof(OutboxMessage))!.FindProperty(nameof(OutboxMessage.LastError))!;

        property.GetColumnType().Should().Be("text");
        property.GetMaxLength().Should().BeGreaterThanOrEqualTo(4000);
    }

    [Fact]
    public void Payload_EhJsonb()
    {
        using var context = CriarContexto();
        var property = context.Model.FindEntityType(typeof(OutboxMessage))!.FindProperty(nameof(OutboxMessage.Payload))!;

        property.GetColumnType().Should().Be("jsonb");
    }
}
