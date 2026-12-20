using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Models;
using HomeSync.Api.Models.Nutrition;

namespace HomeSync.Api.Repositories;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public override int SaveChanges()
    {
        ProtectImmutableCreatedAt();
        return base.SaveChanges();
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        ProtectImmutableCreatedAt();
        return base.SaveChangesAsync(cancellationToken);
    }

    // CreatedAt é imutável após a criação. Vários updates mapeiam DTO→entidade e o DTO não carrega
    // CreatedAt → o SetValues do repositório o sobrescreveria para UtcNow (reordena listas por data
    // e perde a criação real). Protege QUALQUER entidade que tenha a propriedade.
    private void ProtectImmutableCreatedAt()
    {
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.State == EntityState.Modified && entry.Metadata.FindProperty("CreatedAt") != null)
            {
                entry.Property("CreatedAt").IsModified = false;
            }
        }
    }

    // Catálogo nutricional de referência
    public DbSet<BaseIngredient> BaseIngredients { get; set; } = null!;
    public DbSet<CommercialProduct> CommercialProducts { get; set; } = null!;
    public DbSet<Synonym> Synonyms { get; set; } = null!;

    // Entidades operacionais
    public DbSet<User> Users { get; set; } = null!;
    public DbSet<Family> Families { get; set; } = null!;
    public DbSet<FamilyAuditLog> FamilyAuditLogs { get; set; } = null!;
    public DbSet<PantryItem> PantryItems { get; set; } = null!;
    public DbSet<Recipe> Recipes { get; set; } = null!;
    public DbSet<ShoppingItem> ShoppingItems { get; set; } = null!;
    public DbSet<DietLog> DietLogs { get; set; } = null!;
    public DbSet<MealPlan> MealPlans { get; set; } = null!;
    public DbSet<WorkoutSplit> WorkoutSplits { get; set; } = null!;
    public DbSet<UserProfile> UserProfiles { get; set; } = null!;
    public DbSet<SystemLog> SystemLogs { get; set; } = null!;
    public DbSet<GlobalProduct> GlobalProducts { get; set; } = null!;
    public DbSet<PurchaseHistory> PurchaseHistories { get; set; } = null!;
    public DbSet<Tag> Tags { get; set; } = null!;
    public DbSet<PurchaseRecord> PurchaseRecords { get; set; } = null!;
    public DbSet<RefreshToken> RefreshTokens { get; set; } = null!;
    public DbSet<PasswordResetToken> PasswordResetTokens { get; set; } = null!;
    public DbSet<HomeSync.Api.Architecture.Events.OutboxMessage> OutboxMessages { get; set; } = null!;

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);
        configurationBuilder.Properties<string>().HaveMaxLength(255);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasPostgresExtension("citext");
        modelBuilder.HasPostgresExtension("pg_trgm");

        // --- Catálogo local de referência nutricional ---
        modelBuilder.Entity<BaseIngredient>()
            .HasIndex(i => i.Name)
            .IsUnique();

        modelBuilder.Entity<BaseIngredient>()
            .HasIndex(i => i.Name, "IX_BaseIngredients_Name_Trigram")
            .HasMethod("gin")
            .HasOperators("gin_trgm_ops");

        modelBuilder.Entity<CommercialProduct>()
            .HasIndex(p => p.Barcode)
            .IsUnique();

        modelBuilder.Entity<Synonym>()
            .HasIndex(s => s.Term);

        // --- Concurrency Checks (OCC) for SQL ---
        modelBuilder.Entity<Recipe>().Property(r => r.Description).HasMaxLength(2000);
        modelBuilder.Entity<SystemLog>().Property(s => s.Message).HasMaxLength(4000);

        modelBuilder.Entity<User>().Property(x => x.Version).IsRowVersion().HasColumnName("xmin");
        modelBuilder.Entity<User>().Property(u => u.Email).HasColumnType("citext");
        modelBuilder.Entity<User>().HasIndex(u => u.Email).IsUnique();
        // Uma conta Google vincula a no máximo um usuário. Parcial: quem nunca usou o Google fica fora.
        modelBuilder.Entity<User>().HasIndex(u => u.GoogleSubject).IsUnique().HasFilter("\"GoogleSubject\" IS NOT NULL");
        modelBuilder.Entity<Family>().Property(x => x.Version).IsRowVersion().HasColumnName("xmin");
        modelBuilder.Entity<FamilyAuditLog>().Property(x => x.Version).IsRowVersion().HasColumnName("xmin");
        modelBuilder.Entity<PantryItem>().Property(x => x.Version).IsRowVersion().HasColumnName("xmin");
        modelBuilder.Entity<Recipe>().Property(x => x.Version).IsRowVersion().HasColumnName("xmin");
        modelBuilder.Entity<ShoppingItem>().Property(x => x.Version).IsRowVersion().HasColumnName("xmin");
        modelBuilder.Entity<DietLog>().Property(x => x.Version).IsRowVersion().HasColumnName("xmin");

        // Dinheiro em decimal com precisão explícita (numeric(12,2)) — R17 nit double->decimal.
        modelBuilder.Entity<PantryItem>().Property(p => p.Price).HasPrecision(12, 2);
        modelBuilder.Entity<ShoppingItem>().Property(s => s.Price).HasPrecision(12, 2);
        modelBuilder.Entity<MealPlan>().Property(x => x.Version).IsRowVersion().HasColumnName("xmin");
        modelBuilder.Entity<WorkoutSplit>().Property(x => x.Version).IsRowVersion().HasColumnName("xmin");
        modelBuilder.Entity<UserProfile>().Property(x => x.Version).IsRowVersion().HasColumnName("xmin");
        modelBuilder.Entity<SystemLog>().Property(x => x.Version).IsRowVersion().HasColumnName("xmin");
        modelBuilder.Entity<GlobalProduct>().Property(x => x.Version).IsRowVersion().HasColumnName("xmin");
        modelBuilder.Entity<GlobalProduct>().HasIndex(gp => gp.Barcode).IsUnique();
        modelBuilder.Entity<PurchaseHistory>().Property(x => x.Version).IsRowVersion().HasColumnName("xmin");
        modelBuilder.Entity<RefreshToken>().Property(x => x.Version).IsRowVersion().HasColumnName("xmin");
        modelBuilder.Entity<RefreshToken>().HasIndex(rt => rt.Token).IsUnique();
        modelBuilder.Entity<RefreshToken>().HasIndex(rt => rt.UserId);

        modelBuilder.Entity<PasswordResetToken>().Property(x => x.Version).IsRowVersion().HasColumnName("xmin");
        modelBuilder.Entity<PasswordResetToken>().HasIndex(t => t.TokenHash).IsUnique();
        modelBuilder.Entity<PasswordResetToken>().HasIndex(t => t.UserId);

        // --- Índices para os padrões de query quentes por perfil (R20-T3) ---
        // Todos os fluxos operacionais filtram por ProfileId (+ campos secundários); sem índice,
        // viram sequential scan que degrada conforme a família acumula histórico.
        modelBuilder.Entity<ShoppingItem>().HasIndex(s => new { s.ProfileId, s.IsChecked, s.CheckedAt });
        modelBuilder.Entity<PantryItem>().HasIndex(p => p.ProfileId);
        modelBuilder.Entity<Recipe>().HasIndex(r => r.ProfileId);
        // R21-B1/T1: ÚNICO — o DietLogWriter faz upsert por dia (read-then-insert). Sem unicidade,
        // dois AddEntry quase simultâneos (uso rápido, replay offline, duas abas) criavam DUAS
        // linhas para o mesmo (perfil, dia); GetDietLogByDate devolvia só uma (entradas somem) e
        // GetDietLogsByRange contava o dia em dobro. O índice único torna o INSERT perdedor um
        // conflito, tratado como upsert idempotente no writer.
        modelBuilder.Entity<DietLog>().HasIndex(d => new { d.ProfileId, d.Date }).IsUnique();
        modelBuilder.Entity<MealPlan>().HasIndex(m => new { m.ProfileId, m.WeekStartDate }).IsUnique();
        // Não é único: o reorder reescreve várias posições no mesmo SaveChanges, e a ordem dos
        // UPDATEs colidiria no meio do caminho.
        modelBuilder.Entity<WorkoutSplit>().HasIndex(w => new { w.ProfileId, w.Position });
        modelBuilder.Entity<User>().HasIndex(u => u.FamilyId);

        // R20-B4/T2: PurchaseHistory é (ProfileId, Name) único, case-insensitive via citext — o
        // handler faz read-then-insert; sob concorrência (multi-instância) dois eventos do mesmo
        // produto duplicavam a linha. O índice único transforma a corrida perdedora em falha de
        // commit, que o BackgroundEventProcessor reexecuta (R20-B5) → re-lê e incrementa.
        modelBuilder.Entity<PurchaseHistory>().Property(p => p.Name).HasColumnType("citext");
        modelBuilder.Entity<PurchaseHistory>().HasIndex(p => new { p.ProfileId, p.Name }).IsUnique();

        // --- Tags em 2 níveis (D2/D5) ---
        // A unicidade é case-insensitive (citext) e depende do PAI. Como no Postgres NULLs são
        // distintos entre si, um índice único sobre (ProfileId, Scope, ParentId, Name) NÃO
        // impediria duas principais "Geral" no mesmo perfil (ambas com ParentId NULL). Por isso
        // são DOIS índices parciais complementares — um por nível.
        modelBuilder.Entity<Tag>().Property(x => x.Version).IsRowVersion().HasColumnName("xmin");
        modelBuilder.Entity<Tag>().Property(t => t.Name).HasColumnType("citext");
        modelBuilder.Entity<Tag>()
            .HasIndex(t => new { t.ProfileId, t.Scope, t.Name }, "IX_Tags_Profile_Scope_Name_Root")
            .IsUnique()
            .HasFilter("\"ParentId\" IS NULL");
        modelBuilder.Entity<Tag>()
            .HasIndex(t => new { t.ProfileId, t.Scope, t.ParentId, t.Name }, "IX_Tags_Profile_Scope_Parent_Name")
            .IsUnique()
            .HasFilter("\"ParentId\" IS NOT NULL");
        // Apagar uma principal apaga as subtags (os itens são realocados no handler antes disso).
        modelBuilder.Entity<Tag>()
            .HasOne<Tag>()
            .WithMany()
            .HasForeignKey(t => t.ParentId)
            .OnDelete(DeleteBehavior.Cascade);

        // Item órfão de tag cai na "Geral" (D4) — o handler de exclusão faz a realocação; o
        // SetNull é a rede de segurança para exclusões fora do caminho feliz.
        modelBuilder.Entity<ShoppingItem>()
            .HasOne<Tag>()
            .WithMany()
            .HasForeignKey(s => s.TagId)
            .OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<ShoppingItem>().HasIndex(s => s.TagId);

        // --- Registro de compra (Fase 3) ---
        // A aba Gastos filtra por (perfil, data): sem índice vira sequential scan conforme o
        // histórico cresce — e agora ele CRESCE, porque deixou de ser apagado na finalização.
        modelBuilder.Entity<PurchaseRecord>().Property(x => x.Version).IsRowVersion().HasColumnName("xmin");
        modelBuilder.Entity<PurchaseRecord>().HasIndex(p => new { p.ProfileId, p.PurchasedAt });

        // --- Autoria (R23-D2) ---
        // A exclusão de conta anonimiza filtrando por CreatedByUserId nas quatro tabelas; sem
        // índice, cada exclusão era uma varredura completa de cada uma.
        modelBuilder.Entity<Recipe>().HasIndex(x => x.CreatedByUserId);
        modelBuilder.Entity<PantryItem>().HasIndex(x => x.CreatedByUserId);
        modelBuilder.Entity<ShoppingItem>().HasIndex(x => x.CreatedByUserId);
        modelBuilder.Entity<Tag>().HasIndex(x => x.CreatedByUserId);

        // --- Outbox de eventos de domínio (R23-A2) ---
        modelBuilder.Entity<HomeSync.Api.Architecture.Events.OutboxMessage>(outbox =>
        {
            outbox.HasKey(m => m.Id);
            outbox.Property(m => m.Type).HasMaxLength(300).IsRequired();
            // jsonb: inspecionável com operadores JSON do Postgres ao investigar um dead-letter.
            outbox.Property(m => m.Payload).HasColumnType("jsonb").IsRequired();
            // text, não o varchar(255) da convenção global: o processador grava a exceção com stack
            // trace (até 4000 caracteres). Com 255 o UPDATE da falha estourava, Attempts nunca subia
            // e a mensagem envenenada era reprocessada para sempre sem virar dead-letter.
            outbox.Property(m => m.LastError).HasColumnType("text").HasMaxLength(4000);
            // Índice PARCIAL: o processador só procura pendentes, e a tabela cresce com processadas.
            outbox.HasIndex(m => m.OccurredOn)
                .HasDatabaseName("IX_OutboxMessages_Pending")
                .HasFilter("\"ProcessedAt\" IS NULL");
        });

        // --- JSON Value Converters + Comparers ---
        // Converters serializam para texto; comparers garantem change tracking correto em coleções.

        static Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer<List<T>> MakeListComparer<T>() =>
            new(
                (a, b) => JsonSerializer.Serialize(a) == JsonSerializer.Serialize(b),
                c => JsonSerializer.Serialize(c).GetHashCode(),
                c => JsonSerializer.Deserialize<List<T>>(JsonSerializer.Serialize(c))!
            );


        // List<int?>
        var intNullableListConverter = new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<List<int?>, string>(
            v => JsonSerializer.Serialize(v, (JsonSerializerOptions)null!),
            v => JsonSerializer.Deserialize<List<int?>>(v, (JsonSerializerOptions)null!) ?? new List<int?>()
        );
        var intNullableListComparer = MakeListComparer<int?>();

        // Macros (nullable and non-nullable)
        var macrosNullableConverter = new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<Macros?, string>(
            v => JsonSerializer.Serialize(v, (JsonSerializerOptions)null!),
            v => JsonSerializer.Deserialize<Macros>(v, (JsonSerializerOptions)null!)
        );
        var macrosConverter = new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<Macros, string>(
            v => JsonSerializer.Serialize(v, (JsonSerializerOptions)null!),
            v => JsonSerializer.Deserialize<Macros>(v, (JsonSerializerOptions)null!) ?? new Macros()
        );

        // List<Ingredient>
        var ingredientListConverter = new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<List<Ingredient>, string>(
            v => JsonSerializer.Serialize(v, (JsonSerializerOptions)null!),
            v => JsonSerializer.Deserialize<List<Ingredient>>(v, (JsonSerializerOptions)null!) ?? new List<Ingredient>()
        );
        var ingredientListComparer = MakeListComparer<Ingredient>();

        // List<DietEntry>
        var dietEntryListConverter = new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<List<DietEntry>, string>(
            v => JsonSerializer.Serialize(v, (JsonSerializerOptions)null!),
            v => JsonSerializer.Deserialize<List<DietEntry>>(v, (JsonSerializerOptions)null!) ?? new List<DietEntry>()
        );
        var dietEntryListComparer = MakeListComparer<DietEntry>();

        // List<PurchaseRecordItem>
        var purchaseItemListConverter = new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<List<PurchaseRecordItem>, string>(
            v => JsonSerializer.Serialize(v, (JsonSerializerOptions)null!),
            v => JsonSerializer.Deserialize<List<PurchaseRecordItem>>(v, (JsonSerializerOptions)null!) ?? new List<PurchaseRecordItem>()
        );
        var purchaseItemListComparer = MakeListComparer<PurchaseRecordItem>();

        // List<MealPlanEntry>
        var mealPlanEntryListConverter = new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<List<MealPlanEntry>, string>(
            v => JsonSerializer.Serialize(v, (JsonSerializerOptions)null!),
            v => JsonSerializer.Deserialize<List<MealPlanEntry>>(v, (JsonSerializerOptions)null!) ?? new List<MealPlanEntry>()
        );
        var mealPlanEntryListComparer = MakeListComparer<MealPlanEntry>();

        // List<WorkoutRoutine>
        var workoutRoutineListConverter = new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<List<WorkoutRoutine>, string>(
            v => JsonSerializer.Serialize(v, (JsonSerializerOptions)null!),
            v => JsonSerializer.Deserialize<List<WorkoutRoutine>>(v, (JsonSerializerOptions)null!) ?? new List<WorkoutRoutine>()
        );
        var workoutRoutineListComparer = MakeListComparer<WorkoutRoutine>();

        // Apply converters + comparers
        modelBuilder.Entity<User>().Property(e => e.AllowedTabs).HasColumnType("text[]");
        modelBuilder.Entity<PantryItem>().Property(e => e.MatchPatterns).HasColumnType("text[]");
        modelBuilder.Entity<Recipe>().Property(e => e.Tags).HasColumnType("text[]");
        modelBuilder.Entity<Recipe>().Property(e => e.Steps).HasColumnType("text[]");
        modelBuilder.Entity<Recipe>().Property(e => e.StepTimers).HasConversion(intNullableListConverter, intNullableListComparer);
        modelBuilder.Entity<ShoppingItem>().Property(e => e.Tags).HasColumnType("text[]");
        modelBuilder.Entity<PantryItem>().Property(e => e.MacrosPer100).HasConversion(macrosNullableConverter);
        modelBuilder.Entity<Recipe>().Property(e => e.Macros).HasConversion(macrosNullableConverter);
        modelBuilder.Entity<GlobalProduct>().Property(e => e.MacrosPer100).HasConversion(macrosConverter);
        modelBuilder.Entity<Recipe>().Property(e => e.Ingredients).HasConversion(ingredientListConverter, ingredientListComparer);
        modelBuilder.Entity<DietLog>().Property(e => e.Entries).HasConversion(dietEntryListConverter, dietEntryListComparer);
        modelBuilder.Entity<MealPlan>().Property(e => e.Entries).HasConversion(mealPlanEntryListConverter, mealPlanEntryListComparer);
        modelBuilder.Entity<PurchaseRecord>().Property(e => e.Items).HasConversion(purchaseItemListConverter, purchaseItemListComparer);
        // O JSON de itens não cabe no limite global de 255 caracteres das strings.
        modelBuilder.Entity<PurchaseRecord>().Property(e => e.Items).HasColumnType("text");
        modelBuilder.Entity<WorkoutSplit>().Property(e => e.Routines).HasConversion(workoutRoutineListConverter, workoutRoutineListComparer);
        modelBuilder.Entity<WorkoutSplit>().Property(e => e.Routines).HasColumnType("text");

        // --- Seed data for BaseIngredient ---
        modelBuilder.Entity<BaseIngredient>().HasData(
            new BaseIngredient { Id = 1, Name = "arroz integral", Calories = 124, Carbs = 25.8, Proteins = 2.6, Fats = 1.0, Fiber = 1.8, Sodium = 1, DefaultUnit = "kg", UsageFrequency = 10 },
            new BaseIngredient { Id = 2, Name = "peito de frango", Calories = 159, Carbs = 0, Proteins = 32.0, Fats = 2.5, Fiber = 0, Sodium = 50, DefaultUnit = "kg", UsageFrequency = 25 },
            new BaseIngredient { Id = 3, Name = "feijao carioca", Calories = 76, Carbs = 13.6, Proteins = 4.8, Fats = 0.5, Fiber = 8.5, Sodium = 2, DefaultUnit = "kg", UsageFrequency = 8 },
            new BaseIngredient { Id = 4, Name = "leite integral", Calories = 60, Carbs = 4.7, Proteins = 3.0, Fats = 3.3, Fiber = 0, Sodium = 50, DefaultUnit = "L", UsageFrequency = 15 },
            new BaseIngredient { Id = 5, Name = "banana prata", Calories = 98, Carbs = 26.0, Proteins = 1.3, Fats = 0.3, Fiber = 2.0, Sodium = 0, DefaultUnit = "un", UsageFrequency = 12 },
            new BaseIngredient { Id = 6, Name = "ovo cozido", Calories = 155, Carbs = 1.1, Proteins = 13.0, Fats = 11.0, Fiber = 0, Sodium = 124, DefaultUnit = "un", UsageFrequency = 20 },
            new BaseIngredient { Id = 7, Name = "mandioca", Calories = 160, Carbs = 38.0, Proteins = 1.3, Fats = 0.3, Fiber = 1.8, Sodium = 2, DefaultUnit = "kg", UsageFrequency = 5 }
        );

        // --- Seed data for Synonym ---
        modelBuilder.Entity<Synonym>().HasData(
            new Synonym { Id = 1, Term = "macaxeira", BaseIngredientId = 7 },
            new Synonym { Id = 2, Term = "aipim", BaseIngredientId = 7 }
        );

        // --- Seed data for CommercialProduct (popular products) ---
        modelBuilder.Entity<CommercialProduct>().HasData(
            new CommercialProduct
            {
                Id = 1,
                Barcode = "7891000077067",
                Brand = "Nestlé",
                Name = "leite condensado moça",
                Calories = 325,
                Carbs = 54.0,
                Proteins = 7.2,
                Fats = 8.0,
                Fiber = 0,
                Sodium = 85,
                BaseIngredientId = 4
            },
            new CommercialProduct
            {
                Id = 2,
                Barcode = "7891000100109",
                Brand = "Nestlé",
                Name = "achocolatado em pó nescau",
                Calories = 370,
                Carbs = 85.0,
                Proteins = 3.5,
                Fats = 1.5,
                Fiber = 5.0,
                Sodium = 120,
                BaseIngredientId = null
            },
            new CommercialProduct
            {
                Id = 3,
                Barcode = "7896005800049",
                Brand = "Piraquê",
                Name = "biscoito de queijo piraquê",
                Calories = 480,
                Carbs = 60.0,
                Proteins = 8.0,
                Fats = 24.0,
                Fiber = 2.0,
                Sodium = 800,
                BaseIngredientId = null
            }
        );
    }
}
