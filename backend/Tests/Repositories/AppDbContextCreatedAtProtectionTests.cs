using FluentAssertions;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using Microsoft.EntityFrameworkCore;

namespace HomeSync.Api.Tests.Repositories;

public class AppDbContextCreatedAtProtectionTests
{
    [Fact]
    public async Task SaveChanges_NaoSobrescreveCreatedAt_EmUpdate()
    {
        // Regressão: updates via Map<Entity>(dto) traziam CreatedAt=UtcNow (o DTO não o carrega) e
        // o SetValues o sobrescrevia. O override no AppDbContext protege o campo.
        var dbName = Guid.NewGuid().ToString();
        AppDbContext NewContext() => new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(dbName).Options);

        var original = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var id = Guid.NewGuid().ToString();

        await using (var ctx = NewContext())
        {
            ctx.Recipes.Add(new Recipe { Id = id, Title = "Bolo", ProfileId = "p1", CreatedAt = original });
            await ctx.SaveChangesAsync();
        }

        await using (var ctx = NewContext())
        {
            // Simula o update: entidade destacada com CreatedAt = agora (como o Map<Recipe>(dto)).
            ctx.Recipes.Update(new Recipe { Id = id, Title = "Bolo editado", ProfileId = "p1", CreatedAt = DateTime.UtcNow });
            await ctx.SaveChangesAsync();
        }

        await using (var ctx = NewContext())
        {
            var reloaded = await ctx.Recipes.FindAsync(id);
            reloaded!.CreatedAt.Should().Be(original);   // preservado
            reloaded.Title.Should().Be("Bolo editado");  // demais campos atualizados
        }
    }
}
