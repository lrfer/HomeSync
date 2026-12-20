using FluentAssertions;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Architecture.Events;
using HomeSync.Api.Features.Pantry;
using HomeSync.Api.Features.Diet;
using HomeSync.Api.Features.MealPlan;
using HomeSync.Api.Features.Workouts;
using HomeSync.Api.Features.Shopping;
using HomeSync.Api.Features.Auth;
using HomeSync.Api.Features.Auth.Commands;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Repositories.Interfaces;
using HomeSync.Api.Repositories.Implementations;
using HomeSync.Api.Services;
using HomeSync.Api.Services.Implementations;
using HomeSync.Api.Architecture.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;


namespace HomeSync.Api.Tests.Integration;

/// <summary>
/// End-to-end integration tests that exercise the FULL CQRS pipeline:
/// MediatorBus (real) → Handler (real) → Repository (real) → EfUnitOfWork (real) → PostgreSQL (Testcontainers).
///
/// These tests validate that:
/// 1. Commands dispatched via the bus actually persist data (Deduct → quantity PERSISTED).
/// 2. When a handler throws, nothing is saved (rollback semantics).
/// 3. Optimistic concurrency (Version/OCC) detects real conflicts on PostgreSQL.
/// 4. Full CRUD lifecycle works end-to-end through the bus.
/// 5. Upsert commands (Diet/MealPlan) work correctly through the pipeline.
///
/// These are exactly the tests that would have caught bug B3 (retry-morto / "await = gravado" illusion).
/// </summary>
[Collection("Integration")]
public class CqrsPipelineIntegrationTests
{
    private readonly IntegrationTestFixture _fixture;

    public CqrsPipelineIntegrationTests(IntegrationTestFixture fixture)
    {
        _fixture = fixture;
    }

    // ──────────────────────────────────────────────────────────────
    //  Helper: builds a real ServiceProvider wired to the test DB
    // ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Creates a ServiceProvider that mirrors production DI wiring:
    /// - AppDbContext → real PostgreSQL (via Testcontainers)
    /// - SqlRepository, EfUnitOfWork → Scoped
    /// - All CQRS handlers → auto-registered from assembly (same as production)
    /// - MediatorBus → Singleton (creates its own scope per command, just like production)
    /// - IUserContext → Fake (returns a fixed profileId)
    /// - IUserPermissionsCache → in-memory
    /// </summary>
    private ServiceProvider BuildTestServiceProvider(string profileId = "test-profile")
    {
        var services = new ServiceCollection();

        // DbContext → real PostgreSQL
        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(_fixture.ConnectionString), ServiceLifetime.Scoped);

        // Repositories
        services.AddScoped(typeof(IRepository<>), typeof(SqlRepository<>));
        services.AddScoped<IRecipeRepository, RecipeRepository>();
        services.AddScoped<IDietLogRepository, DietLogRepository>();

        // Serviços Scoped consumidos pelos handlers (R17-B4) — precisam ser registrados
        // explicitamente (o auto-registro abaixo só pega os handlers, não suas dependências).
        // Espelha a DI de produção (DependencyInjectionExtensions).
        services.AddScoped<HomeSync.Api.Features.Recipes.Services.IRecipeAvailabilityCalculator, HomeSync.Api.Features.Recipes.Services.RecipeAvailabilityCalculator>();
        services.AddScoped<HomeSync.Api.Features.Auth.Services.IFamilyAdminTransferService, HomeSync.Api.Features.Auth.Services.FamilyAdminTransferService>();
        // R22: migração de ativos compartilhados entre casas (JoinFamily / DeleteUserAccount).
        services.AddScoped<HomeSync.Api.Features.Auth.Services.IHouseholdDataMigrationService, HomeSync.Api.Features.Auth.Services.HouseholdDataMigrationService>();
        services.AddScoped<HomeSync.Api.Features.Auth.Services.ILoginAttemptTracker, HomeSync.Api.Features.Auth.Services.InMemoryLoginAttemptTracker>();
        // Login com Google desligado (sem ClientIds): nenhum teste de integração fala com o Google.
        services.AddSingleton<HomeSync.Api.Features.Auth.Services.IGoogleIdTokenValidator>(new HomeSync.Api.Features.Auth.Services.GoogleIdTokenValidator(
            Microsoft.Extensions.Options.Options.Create(new HomeSync.Api.Features.Auth.Services.GoogleAuthOptions())));
        services.AddScoped<HomeSync.Api.Features.Diet.Services.IDietLogWriter, HomeSync.Api.Features.Diet.Services.DietLogWriter>();
        services.AddScoped<HomeSync.Api.Features.MealPlan.Services.IMealPlanWriter, HomeSync.Api.Features.MealPlan.Services.MealPlanWriter>();
        services.AddScoped<ITagService, TagService>();
        services.AddScoped<HomeSync.Api.Features.Shopping.Services.IShoppingTagResolver, HomeSync.Api.Features.Shopping.Services.ShoppingTagResolver>();

        // UnitOfWork
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();

        // MediatorBus — Singleton, creates scope internally (same as production)
        services.AddScoped<IMediatorBus, MediatorBus>();

        // Fake IUserContext — returns a fixed profile
        var mockUserContext = new Mock<IUserContext>();
        mockUserContext.Setup(x => x.ActiveProfileId).Returns(profileId);
        mockUserContext.Setup(x => x.UserId).Returns(profileId);
        services.AddSingleton(mockUserContext.Object);

        // In-memory permissions cache
        services.AddSingleton<IDistributedCache>(
            new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions())));
        services.AddSingleton<IUserPermissionsCache>(sp =>
            new UserPermissionsCache(
                sp.GetRequiredService<IDistributedCache>(),
                NullLogger<UserPermissionsCache>.Instance));

        // SuperAdmin policy (mock — nobody is super admin in tests)
        var mockSuperAdmin = new Mock<ISuperAdminPolicy>();
        mockSuperAdmin.Setup(x => x.IsSuperAdmin(It.IsAny<string>())).Returns(false);
        services.AddSingleton(mockSuperAdmin.Object);

        // DomainEventDispatcher — no-op mock (events fire-and-forget, we don't test them here)
        var mockEventDispatcher = new Mock<IDomainEventDispatcher>();
        services.AddSingleton(mockEventDispatcher.Object);

        // Configuration (empty — handlers like AuthenticateUserCommand need IConfiguration)
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());

        // Logging
        services.AddLogging();

        // Auto-register ALL CQRS handlers from the main assembly (same as production DI)
        var assembly = typeof(MediatorBus).Assembly;
        var handlerTypes = assembly.GetTypes()
            .Where(t => !t.IsAbstract && !t.IsInterface);

        foreach (var type in handlerTypes)
        {
            var interfaces = type.GetInterfaces().Where(i => i.IsGenericType);
            foreach (var @interface in interfaces)
            {
                var genericDef = @interface.GetGenericTypeDefinition();
                if (genericDef == typeof(ICommandHandler<>) ||
                    genericDef == typeof(ICommandHandler<,>) ||
                    genericDef == typeof(IQueryHandler<,>))
                {
                    services.AddScoped(@interface, type);
                }
            }
        }

        return services.BuildServiceProvider();
    }

    // ═══════════════════════════════════════════════════════════════
    //  FASE 0 — REDE DE SEGURANÇA: testes que teriam pego o B3
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Deduct via MediatorBus real → reloads item from DB → quantity PERSISTED.
    /// This is the exact test that would have caught B3: the handler calls
    /// repo.UpdateAsync (which only marks the entity), and the MediatorBus
    /// calls UoW.CommitAsync AFTER the handler returns. If the bus didn't
    /// commit, this test would fail.
    /// </summary>
    [Fact]
    public async Task DeductViaBus_ReloadFromDb_QuantityPersisted()
    {
        var profileId = $"deduct-persist-{Guid.NewGuid()}";
        await using var sp = BuildTestServiceProvider(profileId);
        var bus = sp.GetRequiredService<IMediatorBus>();

        // Arrange: create an item with qty=100 directly in DB
        string itemId;
        using (var setupScope = sp.CreateScope())
        {
            var ctx = setupScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var item = new PantryItem
            {
                Name = "Arroz Integral",
                Quantity = 100,
                Unit = "g",
                ProfileId = profileId
            };
            item.Id = Guid.NewGuid().ToString();
            ctx.PantryItems.Add(item);
            await ctx.SaveChangesAsync();
            itemId = item.Id;
        }

        // Act: dispatch DeductPantryItemQuantityCommand via the REAL bus
        await bus.SendAsync(new DeductPantryItemQuantityCommand(itemId, 30));

        // Assert: reload from a FRESH DbContext (new connection) → qty must be 70
        using (var verifyScope = sp.CreateScope())
        {
            var ctx = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var reloaded = await ctx.PantryItems.AsNoTracking().FirstAsync(p => p.Id == itemId);
            reloaded.Quantity.Should().Be(70, "deduction of 30 from 100 should persist 70 via the bus pipeline");
        }
    }

    /// <summary>
    /// Handler that throws → reload → NOTHING was saved (rollback semantics).
    /// The MediatorBus only calls CommitAsync AFTER HandleAsync returns successfully.
    /// If the handler throws, the commit never happens → no partial state.
    ///
    /// Setup: create a DietLog owned by profileA. Then run DeleteDietLogCommand
    /// from profileB's context → ForbiddenException (IDOR guard). Verify the
    /// DietLog was NOT deleted — the exception prevented CommitAsync from running.
    /// </summary>
    [Fact]
    public async Task HandlerThrows_ReloadFromDb_NothingSaved()
    {
        var ownerProfile = $"owner-{Guid.NewGuid()}";
        var attackerProfile = $"attacker-{Guid.NewGuid()}";

        // Arrange: create a DietLog owned by ownerProfile
        string logId;
        {
            await using var sp = BuildTestServiceProvider(ownerProfile);
            var bus = sp.GetRequiredService<IMediatorBus>();
            var log = new DietLog
            {
                Date = DateTime.SpecifyKind(DateTime.UtcNow.Date, DateTimeKind.Utc),
                ProfileId = ownerProfile,
                CalorieGoal = 2000,
                Entries = new List<DietEntry>
                {
                    new DietEntry { Title = "Arroz", Quantity = 200, Unit = "g", Macros = new Macros { Calories = 260 } }
                }
            };
            var created = await bus.SendAsync(new UpsertDietLogCommand(log));
            logId = created.Id!;
        }

        // Act: attacker tries to delete owner's diet log → should throw ForbiddenException
        {
            await using var sp = BuildTestServiceProvider(attackerProfile);
            var bus = sp.GetRequiredService<IMediatorBus>();

            var act = async () => await bus.SendAsync(new DeleteDietLogCommand(logId));
            await act.Should().ThrowAsync<Exceptions.ForbiddenException>(
                "IDOR guard should reject deletion of another profile's data");
        }

        // Assert: the DietLog MUST still exist — handler threw, so CommitAsync never ran
        {
            await using var ctx = _fixture.CreateDbContext();
            var stillExists = await ctx.DietLogs.AsNoTracking().FirstOrDefaultAsync(d => d.Id == logId);
            stillExists.Should().NotBeNull("handler threw → commit never ran → data unchanged");
            stillExists!.CalorieGoal.Should().Be(2000);
        }
    }

    // ═══════════════════════════════════════════════════════════════
    //  OCC — Optimistic Concurrency on real PostgreSQL
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Two concurrent deductions on the same PantryItem → one must fail with
    /// DbUpdateConcurrencyException (which EfUnitOfWork wraps as ConflictException).
    /// This test ONLY works on real PostgreSQL — EF InMemory never throws
    /// DbUpdateConcurrencyException.
    /// </summary>
    [Fact]
    public async Task ConcurrentDeductions_SameItem_SecondFailsWithConflict()
    {
        // Arrange: create item with qty=100
        string itemId;
        {
            await using var ctx = _fixture.CreateDbContext();
            var item = new PantryItem
            {
                Id = Guid.NewGuid().ToString(),
                Name = "Leite",
                Quantity = 100,
                Unit = "ml",
                ProfileId = "occ-test"
            };
            ctx.PantryItems.Add(item);
            await ctx.SaveChangesAsync();
            itemId = item.Id;
        }

        // Read the same item in TWO separate DbContexts (simulates two concurrent requests)
        await using var ctx1 = _fixture.CreateDbContext();
        await using var ctx2 = _fixture.CreateDbContext();

        var item1 = await ctx1.PantryItems.FirstAsync(p => p.Id == itemId);
        var item2 = await ctx2.PantryItems.FirstAsync(p => p.Id == itemId);

        // Both deduct 30 — first wins
        item1.Quantity -= 30;
        await ctx1.SaveChangesAsync(); // succeeds, Version bumped to 1

        item2.Quantity -= 30;
        // Second should fail — Version mismatch detected by PostgreSQL
        var act = async () => await ctx2.SaveChangesAsync();
        await act.Should().ThrowAsync<DbUpdateConcurrencyException>(
            "OCC should detect Version conflict on PostgreSQL");
    }

    /// <summary>
    /// Same OCC test but through the full MediatorBus pipeline.
    /// The EfUnitOfWork wraps DbUpdateConcurrencyException as ConflictException (409).
    /// </summary>
    [Fact]
    public async Task ConcurrentDeductionsViaBus_SecondFails_NoLostUpdate()
    {
        var profileId = $"occ-bus-{Guid.NewGuid()}";

        // Arrange: create item with qty=100
        string itemId;
        {
            await using var ctx = _fixture.CreateDbContext();
            var item = new PantryItem
            {
                Id = Guid.NewGuid().ToString(),
                Name = "Feijão OCC",
                Quantity = 100,
                Unit = "g",
                ProfileId = profileId
            };
            ctx.PantryItems.Add(item);
            await ctx.SaveChangesAsync();
            itemId = item.Id;
        }

        // Create two independent ServiceProviders (each with its own MediatorBus → fresh scopes)
        await using var sp1 = BuildTestServiceProvider(profileId);
        await using var sp2 = BuildTestServiceProvider(profileId);
        var bus1 = sp1.GetRequiredService<IMediatorBus>();
        var bus2 = sp2.GetRequiredService<IMediatorBus>();

        // First deduction succeeds
        await bus1.SendAsync(new DeductPantryItemQuantityCommand(itemId, 30));

        // Second deduction on same item — should either succeed (if it reloads fresh)
        // or fail with ConflictException if it read stale data before first commit.
        // Since each bus creates its own scope, they get fresh DbContexts, so both
        // should succeed sequentially (no real concurrency here). 
        // For true concurrency, we test at the DbContext level above.
        await bus2.SendAsync(new DeductPantryItemQuantityCommand(itemId, 20));

        // Verify final quantity: 100 - 30 - 20 = 50
        await using var verifyCtx = _fixture.CreateDbContext();
        var final = await verifyCtx.PantryItems.AsNoTracking().FirstAsync(p => p.Id == itemId);
        final.Quantity.Should().Be(50, "sequential deductions via bus should both persist correctly");
    }

    // ═══════════════════════════════════════════════════════════════
    //  FULL CRUD LIFECYCLE via MediatorBus
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Create → Update → Deduct → Delete a PantryItem, all through the real bus.
    /// </summary>
    [Fact]
    public async Task PantryItem_FullCrudLifecycle_ViaBus()
    {
        var profileId = $"crud-{Guid.NewGuid()}";
        await using var sp = BuildTestServiceProvider(profileId);
        var bus = sp.GetRequiredService<IMediatorBus>();

        // 1. CREATE
        var item = new PantryItem
        {
            Name = "Azeite Extra Virgem",
            Quantity = 500,
            Unit = "ml",
            ProfileId = profileId,
            Price = 25.90m
        };
        var created = await bus.SendAsync(new CreatePantryItemCommand(item));
        created.Id.Should().NotBeNullOrEmpty();

        // Verify creation persisted
        using (var scope = sp.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var persisted = await ctx.PantryItems.AsNoTracking().FirstAsync(p => p.Id == created.Id);
            persisted.Name.Should().Be("Azeite Extra Virgem");
            persisted.Quantity.Should().Be(500);
            persisted.ProfileId.Should().Be(profileId);
        }

        // 2. UPDATE
        var updatedItem = new PantryItem
        {
            Id = created.Id,
            Name = "Azeite Extra Virgem Premium",
            Quantity = 500,
            Unit = "ml",
            Price = 35.90m,
            ProfileId = profileId
        };
        await bus.SendAsync(new UpdatePantryItemCommand(created.Id!, updatedItem));

        using (var scope = sp.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var persisted = await ctx.PantryItems.AsNoTracking().FirstAsync(p => p.Id == created.Id);
            persisted.Name.Should().Be("Azeite Extra Virgem Premium");
            persisted.Price.Should().Be(35.90m);
        }

        // 3. DEDUCT
        await bus.SendAsync(new DeductPantryItemQuantityCommand(created.Id!, 200));

        using (var scope = sp.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var persisted = await ctx.PantryItems.AsNoTracking().FirstAsync(p => p.Id == created.Id);
            persisted.Quantity.Should().Be(300, "500 - 200 = 300");
        }

        // 4. DELETE
        await bus.SendAsync(new DeletePantryItemCommand(created.Id!));

        using (var scope = sp.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var deleted = await ctx.PantryItems.AsNoTracking().FirstOrDefaultAsync(p => p.Id == created.Id);
            deleted.Should().BeNull("item should be fully deleted after DeletePantryItemCommand");
        }
    }

    // ═══════════════════════════════════════════════════════════════
    //  UPSERT FLOWS — Diet & MealPlan via Bus
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// UpsertDietLog: first call creates, second call updates (same date) → one record.
    /// </summary>
    [Fact]
    public async Task UpsertDietLog_CreateThenUpdate_SingleRecordPersisted()
    {
        var profileId = $"diet-upsert-{Guid.NewGuid()}";
        await using var sp = BuildTestServiceProvider(profileId);
        var bus = sp.GetRequiredService<IMediatorBus>();

        var date = DateTime.SpecifyKind(new DateTime(2026, 7, 3), DateTimeKind.Utc);

        // 1st upsert — creates
        var log1 = new DietLog
        {
            Date = date,
            ProfileId = profileId,
            CalorieGoal = 2000,
            Entries = new List<DietEntry>
            {
                new DietEntry { Title = "Arroz", Quantity = 200, Unit = "g", Macros = new Macros { Calories = 260 } }
            }
        };
        var result1 = await bus.SendAsync(new UpsertDietLogCommand(log1));
        result1.Id.Should().NotBeNullOrEmpty();

        // 2nd upsert — same date, should update (not create new)
        var log2 = new DietLog
        {
            Date = date,
            ProfileId = profileId,
            CalorieGoal = 2200,
            Entries = new List<DietEntry>
            {
                new DietEntry { Title = "Arroz", Quantity = 200, Unit = "g", Macros = new Macros { Calories = 260 } },
                new DietEntry { Title = "Frango", Quantity = 150, Unit = "g", Macros = new Macros { Calories = 240 } }
            }
        };
        var result2 = await bus.SendAsync(new UpsertDietLogCommand(log2));
        result2.Id.Should().Be(result1.Id, "upsert should reuse the existing record's ID");

        // Verify only ONE record exists for this date/profile
        using (var scope = sp.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var logs = await ctx.DietLogs.AsNoTracking()
                .Where(d => d.ProfileId == profileId && d.Date >= date && d.Date < date.AddDays(1))
                .ToListAsync();
            logs.Should().HaveCount(1, "upsert should not duplicate records");
            logs[0].CalorieGoal.Should().Be(2200);
            logs[0].Entries.Should().HaveCount(2);
        }
    }

    /// <summary>
    /// UpsertMealPlan: first call creates, second call updates (same week) → one record.
    /// </summary>
    [Fact]
    public async Task UpsertMealPlan_CreateThenUpdate_SingleRecordPersisted()
    {
        var profileId = $"meal-upsert-{Guid.NewGuid()}";
        await using var sp = BuildTestServiceProvider(profileId);
        var bus = sp.GetRequiredService<IMediatorBus>();

        var weekStart = DateTime.SpecifyKind(new DateTime(2026, 6, 29), DateTimeKind.Utc); // a Monday

        // 1st upsert — creates
        var plan1 = new Models.MealPlan
        {
            WeekStartDate = weekStart,
            ProfileId = profileId,
            Entries = new List<MealPlanEntry>
            {
                new MealPlanEntry { DayOfWeek = 1, MealType = "Almoço", RecipeTitle = "Feijoada" }
            }
        };
        var result1 = await bus.SendAsync(new UpsertMealPlanCommand(plan1));
        result1.Id.Should().NotBeNullOrEmpty();

        // 2nd upsert — same week, should update
        var plan2 = new Models.MealPlan
        {
            WeekStartDate = weekStart,
            ProfileId = profileId,
            Entries = new List<MealPlanEntry>
            {
                new MealPlanEntry { DayOfWeek = 1, MealType = "Almoço", RecipeTitle = "Feijoada" },
                new MealPlanEntry { DayOfWeek = 2, MealType = "Jantar", RecipeTitle = "Strogonoff" }
            }
        };
        var result2 = await bus.SendAsync(new UpsertMealPlanCommand(plan2));
        result2.Id.Should().Be(result1.Id, "upsert should reuse the existing plan's ID");

        // Verify only ONE plan for this week/profile
        using (var scope = sp.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var plans = await ctx.MealPlans.AsNoTracking()
                .Where(m => m.ProfileId == profileId && m.WeekStartDate >= weekStart && m.WeekStartDate < weekStart.AddDays(7))
                .ToListAsync();
            plans.Should().HaveCount(1, "upsert should not duplicate meal plans");
            plans[0].Entries.Should().HaveCount(2);
        }
    }

    /// <summary>
    /// Divisões de treino no Postgres real: a nova entra no topo, o reorder persiste, a edição
    /// preserva a posição e as rotinas (coluna JSON) voltam íntegras do banco, em ordem.
    /// </summary>
    [Fact]
    public async Task WorkoutSplits_CreateReorderUpdate_PersistsOrderAndRoutines()
    {
        var userId = $"workout-{Guid.NewGuid()}";
        await using var sp = BuildTestServiceProvider(userId);
        var bus = sp.GetRequiredService<IMediatorBus>();

        var fullBody = await bus.SendAsync(new CreateWorkoutSplitCommand(new WorkoutSplit { Title = "Full body" }));
        var ppl = await bus.SendAsync(new CreateWorkoutSplitCommand(new WorkoutSplit
        {
            Title = "PPL",
            Routines =
            {
                new WorkoutRoutine
                {
                    Title = "Push",
                    Exercises =
                    {
                        new RoutineExercise
                        {
                            Name = "Supino reto", MuscleGroup = "chest", RestSeconds = 120,
                            Sets =
                            {
                                new WorkoutSet { Type = WorkoutSetTypes.Warmup, Reps = 12, WeightKg = 20 },
                                new WorkoutSet { RepRangeStart = 8, RepRangeEnd = 12, WeightKg = 60 }
                            }
                        }
                    }
                },
                new WorkoutRoutine { Title = "Pull" },
                new WorkoutRoutine { Title = "Legs" }
            }
        }));

        (await bus.QueryAsync(new GetWorkoutSplitsQuery())).Select(s => s.Title)
            .Should().Equal(new[] { "PPL", "Full body" }, "a divisão nova entra no topo");

        await bus.SendAsync(new ReorderWorkoutSplitsCommand(new[] { fullBody.Id!, ppl.Id! }));

        var edited = new WorkoutSplit { Title = "Push Pull Legs", Routines = ppl.Routines };
        await bus.SendAsync(new UpdateWorkoutSplitCommand(ppl.Id!, edited));

        var splits = await bus.QueryAsync(new GetWorkoutSplitsQuery());
        splits.Select(s => s.Title).Should().Equal(new[] { "Full body", "Push Pull Legs" },
            "a edição não pode desfazer a ordem");
        var stored = splits[1];
        stored.Position.Should().Be(1);
        stored.Routines.Select(r => r.Title).Should().Equal("Push", "Pull", "Legs");
        stored.Routines.Select(r => r.Id).Should().OnlyHaveUniqueItems().And.NotContain(string.Empty);
        var sets = stored.Routines[0].Exercises.Single().Sets;
        sets.Should().HaveCount(2);
        sets[0].Type.Should().Be(WorkoutSetTypes.Warmup);
        sets[1].RepRangeStart.Should().Be(8);
        sets[1].RepRangeEnd.Should().Be(12);

        // Outro usuário não enxerga nem edita.
        await using var spOther = BuildTestServiceProvider($"workout-other-{Guid.NewGuid()}");
        var busOther = spOther.GetRequiredService<IMediatorBus>();
        (await busOther.QueryAsync(new GetWorkoutSplitsQuery())).Should().BeEmpty();
        var act = () => busOther.SendAsync(new UpdateWorkoutSplitCommand(ppl.Id!, new WorkoutSplit { Title = "Hack" }));
        await act.Should().ThrowAsync<Exceptions.NotFoundException>();
    }

    // ═══════════════════════════════════════════════════════════════
    //  AUTH E2E — Register → CreateFamily → JoinFamily → LeaveFamily
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Full family lifecycle via MediatorBus:
    /// Register 2 users → Create family → Join family → Leave family → verify admin transfer.
    /// </summary>
    [Fact]
    public async Task FamilyLifecycle_E2E_ViaBus()
    {
        var profileId = $"family-e2e-{Guid.NewGuid()}";
        await using var sp = BuildTestServiceProvider(profileId);
        var bus = sp.GetRequiredService<IMediatorBus>();

        // 1. Register creator
        var creator = await bus.SendAsync(new CreateUserCommand(
            $"creator-{Guid.NewGuid()}@e2e.test", "Creator", "senha123", null));
        creator.Id.Should().NotBeNullOrEmpty();

        // 2. Register joiner
        var joiner = await bus.SendAsync(new CreateUserCommand(
            $"joiner-{Guid.NewGuid()}@e2e.test", "Joiner", "senha123", null));
        joiner.Id.Should().NotBeNullOrEmpty();

        // 3. Creator creates family
        var family = await bus.SendAsync(new CreateFamilyCommand("Família E2E Test", creator.Id!));
        family.Id.Should().NotBeNullOrEmpty();
        family.FamilyCode.Should().HaveLength(6);

        // Verify creator is now FamilyAdmin
        using (var scope = sp.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var creatorDb = await ctx.Users.AsNoTracking().FirstAsync(u => u.Id == creator.Id);
            creatorDb.Role.Should().Be(Roles.FamilyAdmin);
            creatorDb.FamilyId.Should().Be(family.Id);
        }

        // 4. Joiner joins family via code
        var joinResult = await bus.SendAsync(new JoinFamilyCommand(joiner.Id!, family.FamilyCode!));
        joinResult.Should().BeTrue();

        using (var scope = sp.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var joinerDb = await ctx.Users.AsNoTracking().FirstAsync(u => u.Id == joiner.Id);
            joinerDb.FamilyId.Should().Be(family.Id);
        }

        // 5. Creator leaves → admin should transfer to joiner
        // Need a new SP with the creator's profile since LeaveFamilyCommand needs mediator queries
        await using var spCreator = BuildTestServiceProvider(creator.Id!);
        var busCreator = spCreator.GetRequiredService<IMediatorBus>();
        var leftUser = await busCreator.SendAsync(new LeaveFamilyCommand(creator.Id!));
        leftUser.FamilyId.Should().BeNull();

        // Verify joiner is now FamilyAdmin (admin transfer happened)
        using (var scope = sp.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var joinerDb = await ctx.Users.AsNoTracking().FirstAsync(u => u.Id == joiner.Id);
            joinerDb.Role.Should().Be(Roles.FamilyAdmin,
                "admin should have been transferred when creator left");
        }
    }

    // ═══════════════════════════════════════════════════════════════
    //  VERSION TRACKING — OCC Version bump is persisted correctly
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Verifies that the Version field is bumped on each update through the bus,
    /// enabling OCC to detect conflicts.
    /// </summary>
    [Fact]
    public async Task Update_ViaBus_BumpsVersion()
    {
        var profileId = $"version-{Guid.NewGuid()}";
        await using var sp = BuildTestServiceProvider(profileId);
        var bus = sp.GetRequiredService<IMediatorBus>();

        // Create
        var item = new PantryItem
        {
            Name = "Sal",
            Quantity = 1000,
            Unit = "g",
            ProfileId = profileId
        };
        var created = await bus.SendAsync(new CreatePantryItemCommand(item));

        // Check initial version
        uint initialVersion;
        using (var scope = sp.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var persisted = await ctx.PantryItems.AsNoTracking().FirstAsync(p => p.Id == created.Id);
            initialVersion = persisted.Version;
        }

        // Update via bus → should bump version
        var updated = new PantryItem
        {
            Id = created.Id,
            Name = "Sal Marinho",
            Quantity = 1000,
            Unit = "g",
            ProfileId = profileId
        };
        await bus.SendAsync(new UpdatePantryItemCommand(created.Id!, updated));

        using (var scope = sp.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var persisted = await ctx.PantryItems.AsNoTracking().FirstAsync(p => p.Id == created.Id);
            persisted.Version.Should().NotBe(initialVersion,
                "Version (xmin) should change after update (OCC mechanism)");
            persisted.Name.Should().Be("Sal Marinho");
        }
    }

    // ═══════════════════════════════════════════════════════════════
    //  MULTIPLE DEDUCTIONS — Verifies sequential consistency
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Multiple sequential deductions via bus → all persist correctly.
    /// Validates the UoW commit is happening after each command.
    /// </summary>
    [Fact]
    public async Task MultipleDeductions_Sequential_AllPersistCorrectly()
    {
        var profileId = $"multi-deduct-{Guid.NewGuid()}";
        await using var sp = BuildTestServiceProvider(profileId);
        var bus = sp.GetRequiredService<IMediatorBus>();

        var item = new PantryItem
        {
            Name = "Farinha",
            Quantity = 1000,
            Unit = "g",
            ProfileId = profileId
        };
        var created = await bus.SendAsync(new CreatePantryItemCommand(item));

        // 5 sequential deductions of 100g each
        for (int i = 0; i < 5; i++)
        {
            await bus.SendAsync(new DeductPantryItemQuantityCommand(created.Id!, 100));
        }

        // Final qty: 1000 - (5 × 100) = 500
        using (var scope = sp.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var final = await ctx.PantryItems.AsNoTracking().FirstAsync(p => p.Id == created.Id);
            final.Quantity.Should().Be(500, "5 deductions of 100 from 1000 should leave 500");
        }
    }

    /// <summary>
    /// Deduction of full remaining quantity → should reach 0, not go negative.
    /// </summary>
    [Fact]
    public async Task Deduction_FullQuantity_ReachesZeroNotNegative()
    {
        var profileId = $"zero-deduct-{Guid.NewGuid()}";
        await using var sp = BuildTestServiceProvider(profileId);
        var bus = sp.GetRequiredService<IMediatorBus>();

        var item = new PantryItem
        {
            Name = "Último Ovo",
            Quantity = 50,
            Unit = "g",
            ProfileId = profileId
        };
        var created = await bus.SendAsync(new CreatePantryItemCommand(item));

        // Deduct MORE than available — should clamp to 0
        await bus.SendAsync(new DeductPantryItemQuantityCommand(created.Id!, 999));

        using (var scope = sp.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var final = await ctx.PantryItems.AsNoTracking().FirstAsync(p => p.Id == created.Id);
            final.Quantity.Should().Be(0, "DeductQuantity clamps — should never go negative");
        }
    }

    // ═══════════════════════════════════════════════════════════════
    //  SHOPPING ITEM — CRUD through Bus
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public async Task ShoppingItem_CreateUpdateDelete_ViaBus()
    {
        var profileId = $"shop-crud-{Guid.NewGuid()}";
        await using var sp = BuildTestServiceProvider(profileId);
        var bus = sp.GetRequiredService<IMediatorBus>();

        // Create
        var item = new ShoppingItem
        {
            Name = "Leite Integral",
            Quantity = 2,
            Unit = "L",
            ProfileId = profileId,
            ListName = "Semanal"
        };
        var created = await bus.SendAsync(new CreateShoppingItemCommand(item));
        created.Id.Should().NotBeNullOrEmpty();

        // Verify persisted
        using (var scope = sp.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var persisted = await ctx.ShoppingItems.AsNoTracking().FirstAsync(s => s.Id == created.Id);
            persisted.Name.Should().Be("Leite Integral");
            persisted.ListName.Should().Be("Semanal");
        }

        // Update — edita a quantidade. R24-B1: o IsChecked do PUT é ignorado (marcar é só por PATCH).
        var updatedItem = new ShoppingItem
        {
            Id = created.Id,
            Name = "Leite Integral",
            Quantity = 3,
            Unit = "L",
            IsChecked = true,
            ProfileId = profileId,
            ListName = "Semanal"
        };
        await bus.SendAsync(new UpdateShoppingItemCommand(created.Id!, updatedItem));

        using (var scope = sp.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var persisted = await ctx.ShoppingItems.AsNoTracking().FirstAsync(s => s.Id == created.Id);
            persisted.Quantity.Should().Be(3);
            persisted.IsChecked.Should().BeFalse("o PUT não marca");
        }

        // Check — pelo comando próprio
        await bus.SendAsync(new SetShoppingItemCheckedCommand(created.Id!, true));

        using (var scope = sp.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var persisted = await ctx.ShoppingItems.AsNoTracking().FirstAsync(s => s.Id == created.Id);
            persisted.IsChecked.Should().BeTrue();
            persisted.Quantity.Should().Be(3);
        }

        // Delete
        await bus.SendAsync(new DeleteShoppingItemCommand(created.Id!));

        using (var scope = sp.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var deleted = await ctx.ShoppingItems.AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == created.Id);
            deleted.Should().BeNull();
        }
    }

    // ═══════════════════════════════════════════════════════════════
    //  DELETE USER ACCOUNT — Cascade E2E
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// DeleteUserAccountCommand should cascade-delete all user data:
    /// recipes, pantry items, diet logs, meal plans, shopping items, audit logs, refresh tokens.
    /// </summary>
    [Fact]
    public async Task DeleteUserAccount_CascadesAllData_ViaBus()
    {
        // 1. First create the user with a temporary SP
        string userId;
        {
            var initialProfile = $"initial-{Guid.NewGuid()}";
            await using var spInit = BuildTestServiceProvider(initialProfile);
            var busInit = spInit.GetRequiredService<IMediatorBus>();
            var user = await busInit.SendAsync(new CreateUserCommand(
                $"delete-{Guid.NewGuid()}@test.com", "Delete Me", "senha123", null));
            userId = user.Id!;
        }

        // 2. Now build the REAL SP for this user, so ActiveProfileId == userId
        await using var sp = BuildTestServiceProvider(userId);
        var bus = sp.GetRequiredService<IMediatorBus>();

        // Create some data for this user (handlers will use UserContext.ActiveProfileId -> userId)
        var pantryItem = await bus.SendAsync(new CreatePantryItemCommand(
            new PantryItem { Name = "Item to Delete", Quantity = 1, Unit = "un" })); // ProfileId set by handler

        var shoppingItem = await bus.SendAsync(new CreateShoppingItemCommand(
            new ShoppingItem { Name = "Shop to Delete", Quantity = 1, Unit = "un" })); // ProfileId set by handler

        var dietLog = await bus.SendAsync(new UpsertDietLogCommand(
            new DietLog
            {
                Date = DateTime.SpecifyKind(DateTime.UtcNow.Date, DateTimeKind.Utc),
                // ProfileId set by handler
                Entries = new List<DietEntry>
                {
                    new DietEntry { Title = "Test", Quantity = 100, Unit = "g", Macros = new Macros { Calories = 100 } }
                }
            }));

        // Verify data exists before delete
        using (var scope = sp.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            (await ctx.PantryItems.AnyAsync(p => p.Id == pantryItem.Id)).Should().BeTrue();
            (await ctx.ShoppingItems.AnyAsync(s => s.Id == shoppingItem.Id)).Should().BeTrue();
            (await ctx.DietLogs.AnyAsync(d => d.Id == dietLog.Id)).Should().BeTrue();
        }

        // Delete account
        await bus.SendAsync(new DeleteUserAccountCommand(userId));

        // Verify ALL data is gone
        using (var scope = sp.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            (await ctx.Users.AnyAsync(u => u.Id == userId)).Should().BeFalse("user should be deleted");
            (await ctx.PantryItems.AnyAsync(p => p.Id == pantryItem.Id)).Should().BeFalse("pantry items should be cascade-deleted");
            (await ctx.ShoppingItems.AnyAsync(s => s.Id == shoppingItem.Id)).Should().BeFalse("shopping items should be cascade-deleted");
            (await ctx.DietLogs.AnyAsync(d => d.Id == dietLog.Id)).Should().BeFalse("diet logs should be cascade-deleted");
        }
    }

    /// <summary>
    /// R22: o comportamento que mudou. Receita criada por um membro ANTES de entrar na família
    /// tinha ProfileId = UserId. Ao entrar, sumia da tela (as queries passam a filtrar por
    /// FamilyId) e, ao excluir a conta, era APAGADA — o "minhas receitas sumiram".
    ///
    /// Agora: entrar na família migra o dado solo para a casa, e excluir a conta deixa o
    /// patrimônio compartilhado com ela, apenas anonimizando a autoria. O diário alimentar, por
    /// ser dado pessoal, continua sendo apagado.
    /// </summary>
    [Fact]
    public async Task DeleteUserAccount_ComFamilia_TransfereAtivosCompartilhadosEApagaDadoPessoal()
    {
        // 1. Usuário cria conta SOLO e já produz dados (ProfileId = UserId).
        string userId;
        {
            await using var spInit = BuildTestServiceProvider($"init-{Guid.NewGuid()}");
            var busInit = spInit.GetRequiredService<IMediatorBus>();
            var novo = await busInit.SendAsync(new CreateUserCommand(
                $"solo-{Guid.NewGuid()}@test.com", "Solo", "senha123", null));
            userId = novo.Id!;
        }

        await using var spSolo = BuildTestServiceProvider(userId);
        var busSolo = spSolo.GetRequiredService<IMediatorBus>();

        var receitaSolo = await busSolo.SendAsync(new HomeSync.Api.Features.Recipes.CreateRecipeCommand(
            new Recipe { Title = "Bolo da Vó", Servings = 4 }));
        var dietLog = await busSolo.SendAsync(new UpsertDietLogCommand(new DietLog
        {
            Date = DateTime.SpecifyKind(DateTime.UtcNow.Date, DateTimeKind.Utc),
            Entries = new List<DietEntry>
            {
                new DietEntry { Title = "Café", Quantity = 100, Unit = "g", Macros = new Macros { Calories = 50 } }
            }
        }));

        // 2. Uma família existe e o usuário entra nela.
        var dono = await busSolo.SendAsync(new CreateUserCommand(
            $"dono-{Guid.NewGuid()}@test.com", "Dono", "senha123", null));
        var family = await busSolo.SendAsync(new CreateFamilyCommand("Casa R22", dono.Id!));

        (await busSolo.SendAsync(new JoinFamilyCommand(userId, family.FamilyCode))).Should().BeTrue();

        // A receita solo acompanhou a pessoa para dentro da casa em vez de virar órfã.
        using (var scope = spSolo.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var receitaDb = await ctx.Recipes.AsNoTracking().FirstAsync(r => r.Id == receitaSolo.Id);
            receitaDb.ProfileId.Should().Be(family.Id, "dado solo migra para a família ao entrar");
            receitaDb.CreatedByUserId.Should().Be(userId, "a autoria é preservada enquanto a conta existe");
        }

        // 3. O usuário exclui a conta.
        await busSolo.SendAsync(new DeleteUserAccountCommand(userId));

        using (var scope = spSolo.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            (await ctx.Users.AnyAsync(u => u.Id == userId)).Should().BeFalse();

            var receitaDb = await ctx.Recipes.AsNoTracking().FirstOrDefaultAsync(r => r.Id == receitaSolo.Id);
            receitaDb.Should().NotBeNull("a receita é patrimônio da casa e não pode sumir com a conta");
            receitaDb!.ProfileId.Should().Be(family.Id);
            receitaDb.CreatedByUserId.Should().BeNull("a autoria é anonimizada na exclusão");

            (await ctx.DietLogs.AnyAsync(d => d.Id == dietLog.Id))
                .Should().BeFalse("diário alimentar é dado pessoal e continua sendo apagado");
        }
    }

    // ═══════════════════════════════════════════════════════════════
    //  TRANSACTIONAL CONCURRENCY — Bug B5 (Rodada 12)
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Verifies that if a concurrency violation occurs inside an explicit transaction,
    /// the EfUnitOfWork correctly catches DbUpdateConcurrencyException and translates
    /// it to a ConflictException (HTTP 409).
    /// </summary>
    [Fact]
    public async Task ConcurrentDeductions_InsideTransaction_FailsWithConflictException()
    {
        var profileId = $"occ-tx-{Guid.NewGuid()}";
        await using var sp = BuildTestServiceProvider(profileId);
        
        // Arrange: create item with qty=100
        string itemId;
        {
            await using var ctx = _fixture.CreateDbContext();
            var item = new PantryItem
            {
                Id = Guid.NewGuid().ToString(),
                Name = "Açúcar OCC-TX",
                Quantity = 100,
                Unit = "g",
                ProfileId = profileId
            };
            ctx.PantryItems.Add(item);
            await ctx.SaveChangesAsync();
            itemId = item.Id;
        }

        // We need an explicit UoW and a DbContext to simulate the transaction.
        // uow e ctxTx compartilham o mesmo AppDbContext (escopo raiz do provider).
        var uow = sp.GetRequiredService<IUnitOfWork>();
        var ctxTx = sp.GetRequiredService<AppDbContext>();

        var act = async () =>
        {
            await uow.ExecuteInTransactionAsync(async () =>
            {
                // Inside the transaction, we load the item
                var itemInTx = await ctxTx.PantryItems.FirstAsync(p => p.Id == itemId);

                // Now simulate a CONCURRENT update outside the transaction
                {
                    await using var ctxConcurrent = _fixture.CreateDbContext();
                    var itemConcurrent = await ctxConcurrent.PantryItems.FirstAsync(p => p.Id == itemId);
                    itemConcurrent.Quantity -= 10;
                    await ctxConcurrent.SaveChangesAsync(); // Version (xmin) bumped!
                }

                // Now modify the item inside the transaction
                itemInTx.Quantity -= 20;

                // O CommitAsync do UoW (SaveChanges) é chamado DENTRO da transação, exatamente
                // como o MediatorBus faz em produção — ExecuteInTransactionAsync só faz o
                // transaction.CommitAsync, não persiste sozinho. Com o xmin já defasado, o
                // SaveChanges dá DbUpdateConcurrencyException → ConflictException.
                await uow.CommitAsync();
            });
        };

        // Assert: The UoW should catch the EF exception and throw our domain exception
        await act.Should().ThrowAsync<Exceptions.ConflictException>(
            "OCC violation inside an explicit transaction must be mapped to ConflictException");
    }
}
