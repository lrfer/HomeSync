using System;
using System.Threading.Tasks;
using FluentAssertions;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace HomeSync.Api.Tests.Repositories;

// R17-B2: garante que AppDbContext incrementa Version em cada SaveChanges de entidade MODIFICADA
// (a base da concorrência otimista — sem esse bump, o WHERE Version=@old nunca detecta conflito).
public class AppDbContextVersioningTests
{
    private static AppDbContext NewContext()
        => new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options);

    [Fact]
    public async Task SaveChanges_EntidadeNova_NaoIncrementaVersion()
    {
        await using var ctx = NewContext();
        var item = new PantryItem { Id = "p1", Name = "Arroz", Quantity = 10, Unit = "kg" };
        ctx.PantryItems.Add(item);

        await ctx.SaveChangesAsync();

        item.Version.Should().Be(0, "inserção (Added) não é modificação — o bump só vale para UPDATE");
    }

    [Fact]
    public async Task SaveChanges_EntidadeModificada_IncrementaVersionACadaSalvamento()
    {
        await using var ctx = NewContext();
        var item = new PantryItem { Id = "p1", Name = "Arroz", Quantity = 10, Unit = "kg" };
        ctx.PantryItems.Add(item);
        await ctx.SaveChangesAsync();

        item.Quantity = 7;
        await ctx.SaveChangesAsync();
        item.Version.Should().Be(1);

        item.Quantity = 4;
        await ctx.SaveChangesAsync();
        item.Version.Should().Be(2);
    }

    [Fact]
    public async Task SaveChanges_SemMudancas_NaoIncrementaVersion()
    {
        await using var ctx = NewContext();
        var item = new PantryItem { Id = "p1", Name = "Arroz", Quantity = 10, Unit = "kg" };
        ctx.PantryItems.Add(item);
        await ctx.SaveChangesAsync();

        // Nada mudou desde o último save → nenhuma entidade Modified → Version intacto.
        await ctx.SaveChangesAsync();

        item.Version.Should().Be(0);
    }
}
