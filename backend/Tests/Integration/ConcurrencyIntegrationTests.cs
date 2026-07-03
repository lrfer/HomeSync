using FluentAssertions;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Exceptions;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using Microsoft.EntityFrameworkCore;

namespace HomeSync.Api.Tests.Integration;

/// <summary>
/// Concurrency-specific integration tests on real PostgreSQL.
/// Validates that the OCC (Optimistic Concurrency Control) mechanism works:
/// - Version field is a ConcurrencyToken
/// - AppDbContext.BumpVersions() increments Version on Modified entities
/// - SaveChanges generates "WHERE Version = @old" in the SQL
/// - Two concurrent writes to the same entity → DbUpdateConcurrencyException
/// - EfUnitOfWork translates DbUpdateConcurrencyException → ConflictException (409)
///
/// These tests CANNOT run on EF InMemory — they require real PostgreSQL.
/// </summary>
[Collection("Integration")]
public class ConcurrencyIntegrationTests
{
    private readonly IntegrationTestFixture _fixture;

    public ConcurrencyIntegrationTests(IntegrationTestFixture fixture)
    {
        _fixture = fixture;
    }

    // ═══════════════════════════════════════════════════════════════
    //  Raw DbContext-level concurrency tests
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public async Task TwoConcurrentUpdates_SamePantryItem_SecondThrowsConcurrencyException()
    {
        // Arrange
        string itemId;
        {
            await using var ctx = _fixture.CreateDbContext();
            var item = new PantryItem
            {
                Id = Guid.NewGuid().ToString(),
                Name = "Arroz Concorrente",
                Quantity = 100,
                Unit = "g",
                ProfileId = "occ-raw-1"
            };
            ctx.PantryItems.Add(item);
            await ctx.SaveChangesAsync();
            itemId = item.Id;
        }

        // Read in two separate DbContexts
        await using var ctx1 = _fixture.CreateDbContext();
        await using var ctx2 = _fixture.CreateDbContext();

        var item1 = await ctx1.PantryItems.FirstAsync(p => p.Id == itemId);
        var item2 = await ctx2.PantryItems.FirstAsync(p => p.Id == itemId);

        // First update — succeeds
        item1.Quantity = 80;
        await ctx1.SaveChangesAsync();

        // Second update — same row, stale Version → MUST throw
        item2.Quantity = 60;
        var act = async () => await ctx2.SaveChangesAsync();
        await act.Should().ThrowAsync<DbUpdateConcurrencyException>(
            "Version mismatch should trigger OCC conflict on PostgreSQL");
    }

    [Fact]
    public async Task TwoConcurrentUpdates_SameUser_SecondThrowsConcurrencyException()
    {
        string userId;
        {
            await using var ctx = _fixture.CreateDbContext();
            var user = new User
            {
                Id = Guid.NewGuid().ToString(),
                Name = "User OCC",
                Email = $"occ-user-{Guid.NewGuid()}@test.com",
                PasswordHash = "hash",
                AllowedTabs = new List<string> { AllowedTabs.Recipes }
            };
            ctx.Users.Add(user);
            await ctx.SaveChangesAsync();
            userId = user.Id;
        }

        await using var ctx1 = _fixture.CreateDbContext();
        await using var ctx2 = _fixture.CreateDbContext();

        var user1 = await ctx1.Users.FirstAsync(u => u.Id == userId);
        var user2 = await ctx2.Users.FirstAsync(u => u.Id == userId);

        user1.Name = "Updated by ctx1";
        await ctx1.SaveChangesAsync();

        user2.Name = "Updated by ctx2";
        var act = async () => await ctx2.SaveChangesAsync();
        await act.Should().ThrowAsync<DbUpdateConcurrencyException>();
    }

    [Fact]
    public async Task TwoConcurrentUpdates_SameShoppingItem_SecondThrowsConcurrencyException()
    {
        string itemId;
        {
            await using var ctx = _fixture.CreateDbContext();
            var item = new ShoppingItem
            {
                Id = Guid.NewGuid().ToString(),
                Name = "Leite OCC",
                Quantity = 2,
                Unit = "L",
                ProfileId = "occ-shop-1"
            };
            ctx.ShoppingItems.Add(item);
            await ctx.SaveChangesAsync();
            itemId = item.Id;
        }

        await using var ctx1 = _fixture.CreateDbContext();
        await using var ctx2 = _fixture.CreateDbContext();

        var item1 = await ctx1.ShoppingItems.FirstAsync(s => s.Id == itemId);
        var item2 = await ctx2.ShoppingItems.FirstAsync(s => s.Id == itemId);

        item1.IsChecked = true;
        await ctx1.SaveChangesAsync();

        item2.Quantity = 5;
        var act = async () => await ctx2.SaveChangesAsync();
        await act.Should().ThrowAsync<DbUpdateConcurrencyException>();
    }

    [Fact]
    public async Task TwoConcurrentUpdates_SameRecipe_SecondThrowsConcurrencyException()
    {
        string recipeId;
        {
            await using var ctx = _fixture.CreateDbContext();
            var recipe = new Recipe
            {
                Id = Guid.NewGuid().ToString(),
                Title = "Receita OCC",
                ProfileId = "occ-recipe-1",
                Ingredients = new List<Ingredient>(),
                Steps = new List<string> { "Passo 1" },
                Tags = new List<string> { "test" }
            };
            ctx.Recipes.Add(recipe);
            await ctx.SaveChangesAsync();
            recipeId = recipe.Id;
        }

        await using var ctx1 = _fixture.CreateDbContext();
        await using var ctx2 = _fixture.CreateDbContext();

        var recipe1 = await ctx1.Recipes.FirstAsync(r => r.Id == recipeId);
        var recipe2 = await ctx2.Recipes.FirstAsync(r => r.Id == recipeId);

        recipe1.Title = "Updated by ctx1";
        await ctx1.SaveChangesAsync();

        recipe2.Title = "Updated by ctx2";
        var act = async () => await ctx2.SaveChangesAsync();
        await act.Should().ThrowAsync<DbUpdateConcurrencyException>();
    }

    [Fact]
    public async Task TwoConcurrentUpdates_SameDietLog_SecondThrowsConcurrencyException()
    {
        string logId;
        {
            await using var ctx = _fixture.CreateDbContext();
            var log = new DietLog
            {
                Id = Guid.NewGuid().ToString(),
                Date = DateTime.SpecifyKind(DateTime.UtcNow.Date, DateTimeKind.Utc),
                ProfileId = "occ-diet-1",
                Entries = new List<DietEntry>
                {
                    new DietEntry { Title = "Arroz", Quantity = 200, Unit = "g", Macros = new Macros { Calories = 260 } }
                }
            };
            ctx.DietLogs.Add(log);
            await ctx.SaveChangesAsync();
            logId = log.Id;
        }

        await using var ctx1 = _fixture.CreateDbContext();
        await using var ctx2 = _fixture.CreateDbContext();

        var log1 = await ctx1.DietLogs.FirstAsync(d => d.Id == logId);
        var log2 = await ctx2.DietLogs.FirstAsync(d => d.Id == logId);

        log1.CalorieGoal = 2000;
        await ctx1.SaveChangesAsync();

        log2.CalorieGoal = 2500;
        var act = async () => await ctx2.SaveChangesAsync();
        await act.Should().ThrowAsync<DbUpdateConcurrencyException>();
    }

    // ═══════════════════════════════════════════════════════════════
    //  UnitOfWork-level: DbUpdateConcurrencyException → ConflictException
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Validates that EfUnitOfWork.CommitAsync wraps DbUpdateConcurrencyException
    /// as ConflictException (HTTP 409).
    /// </summary>
    [Fact]
    public async Task EfUnitOfWork_ConcurrencyConflict_ThrowsConflictException()
    {
        string itemId;
        {
            await using var ctx = _fixture.CreateDbContext();
            var item = new PantryItem
            {
                Id = Guid.NewGuid().ToString(),
                Name = "UoW OCC Test",
                Quantity = 100,
                Unit = "g",
                ProfileId = "occ-uow-1"
            };
            ctx.PantryItems.Add(item);
            await ctx.SaveChangesAsync();
            itemId = item.Id;
        }

        // Read in two contexts
        await using var ctx1 = _fixture.CreateDbContext();
        await using var ctx2 = _fixture.CreateDbContext();

        var uow1 = new EfUnitOfWork(ctx1);
        var uow2 = new EfUnitOfWork(ctx2);

        var item1 = await ctx1.PantryItems.FirstAsync(p => p.Id == itemId);
        var item2 = await ctx2.PantryItems.FirstAsync(p => p.Id == itemId);

        // First commit succeeds
        item1.Quantity = 80;
        await uow1.CommitAsync();

        // Second commit — should throw ConflictException (not raw DbUpdateConcurrencyException)
        item2.Quantity = 60;
        var act = async () => await uow2.CommitAsync();
        await act.Should().ThrowAsync<ConflictException>()
            .WithMessage("*concurrencyConflict*",
                "EfUnitOfWork should translate DbUpdateConcurrencyException to ConflictException");
    }

    // ═══════════════════════════════════════════════════════════════
    //  Version bump verification
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Verifies that AppDbContext.BumpVersions() increments Version on modified entities.
    /// </summary>
    [Fact]
    public async Task BumpVersions_OnModifiedEntity_IncrementsVersion()
    {
        await using var ctx = _fixture.CreateDbContext();

        var item = new PantryItem
        {
            Id = Guid.NewGuid().ToString(),
            Name = "Version Bump Test",
            Quantity = 100,
            Unit = "g",
            ProfileId = "version-bump"
        };
        ctx.PantryItems.Add(item);
        await ctx.SaveChangesAsync();
        var v0 = item.Version; // Should be 0 after insert

        // Modify and save — Version should bump
        item.Quantity = 90;
        await ctx.SaveChangesAsync();
        var v1 = item.Version;
        v1.Should().NotBe(v0, "Version (xmin) should change after update");

        // Another modification
        item.Quantity = 80;
        await ctx.SaveChangesAsync();
        var v2 = item.Version;
        v2.Should().NotBe(v1, "Version (xmin) should change after another update");
    }

    /// <summary>
    /// Verifies that Version is NOT bumped for unmodified entities.
    /// </summary>
    [Fact]
    public async Task BumpVersions_OnUnmodifiedEntity_DoesNotIncrement()
    {
        await using var ctx = _fixture.CreateDbContext();

        var item = new PantryItem
        {
            Id = Guid.NewGuid().ToString(),
            Name = "No Bump Test",
            Quantity = 100,
            Unit = "g",
            ProfileId = "no-bump"
        };
        ctx.PantryItems.Add(item);
        await ctx.SaveChangesAsync();
        var v0 = item.Version;

        // Save again without changes — should NOT bump
        await ctx.SaveChangesAsync();
        item.Version.Should().Be(v0, "Version should not change when entity is not modified");
    }

    // ═══════════════════════════════════════════════════════════════
    //  True concurrent tasks (Task.WhenAll) — lost update detection
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Runs two updates truly concurrently (via Task.WhenAll) on the same entity.
    /// At least one must throw DbUpdateConcurrencyException — no lost updates.
    /// </summary>
    [Fact]
    public async Task TrueConcurrentUpdates_AtLeastOneThrows_NoLostUpdate()
    {
        string itemId;
        {
            await using var ctx = _fixture.CreateDbContext();
            var item = new PantryItem
            {
                Id = Guid.NewGuid().ToString(),
                Name = "True Concurrent",
                Quantity = 100,
                Unit = "g",
                ProfileId = "true-conc"
            };
            ctx.PantryItems.Add(item);
            await ctx.SaveChangesAsync();
            itemId = item.Id;
        }

        // Read in two contexts BEFORE either writes
        await using var ctx1 = _fixture.CreateDbContext();
        await using var ctx2 = _fixture.CreateDbContext();

        var item1 = await ctx1.PantryItems.FirstAsync(p => p.Id == itemId);
        var item2 = await ctx2.PantryItems.FirstAsync(p => p.Id == itemId);

        item1.Quantity = 70; // -30
        item2.Quantity = 80; // -20

        // Fire both concurrently
        var task1 = Task.Run(async () => await ctx1.SaveChangesAsync());
        var task2 = Task.Run(async () => await ctx2.SaveChangesAsync());

        Exception? caught = null;
        try
        {
            await Task.WhenAll(task1, task2);
        }
        catch (Exception ex)
        {
            caught = ex;
        }

        // At least ONE must have failed — otherwise we have a lost update
        var anyFailed = task1.IsFaulted || task2.IsFaulted;
        anyFailed.Should().BeTrue(
            "with OCC enabled, two concurrent updates to the same entity must cause at least one failure");

        // The one that succeeded should have persisted its value
        await using var verifyCtx = _fixture.CreateDbContext();
        var final = await verifyCtx.PantryItems.AsNoTracking().FirstAsync(p => p.Id == itemId);
        // It should be either 70 or 80, but NOT 100 (lost both) and NOT some other value
        (final.Quantity == 70 || final.Quantity == 80).Should().BeTrue(
            "the winning update's value should be persisted — not a lost update");
    }
}
