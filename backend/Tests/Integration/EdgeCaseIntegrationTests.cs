using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.DomainEvents;
using HomeSync.Api.Exceptions;
using HomeSync.Api.Features.Recipes;
using HomeSync.Api.Features.Shopping;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Repositories.Implementations;
using HomeSync.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace HomeSync.Api.Tests.Integration;

/// <summary>
/// Edge cases contra o Postgres REAL (Testcontainers) — cenários que o provider InMemory dos
/// UnitTests não exercita: citext (case-insensitivity), índices únicos, isolamento de perfil (IDOR),
/// fluxos transacionais (finish/restock) e a interação PurchaseHistory ↔ handler de domínio (R20).
/// </summary>
[Collection("Integration")]
public class EdgeCaseIntegrationTests
{
    private readonly IntegrationTestFixture _fixture;

    public EdgeCaseIntegrationTests(IntegrationTestFixture fixture)
    {
        _fixture = fixture;
    }

    private ShoppingItemsPurchasedHandler CreatePurchasedHandler(AppDbContext ctx) =>
        new(new SqlRepository<PurchaseHistory>(ctx), ctx, NullLogger<ShoppingItemsPurchasedHandler>.Instance);

    private static ShoppingItemsPurchasedEvent Purchased(string name, string profileId) =>
        new(new List<string> { name }, profileId, "user-1");

    // ─────────────────────────────────────────────────────────────
    //  PurchaseHistory — citext + índice único + handler (R20-B4)
    // ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task PurchaseHistory_CompraMesmoItemCasingDiferente_IncrementaMesmaLinha_NaoDuplica()
    {
        var profileId = $"ph-inc-{Guid.NewGuid()}";

        // 1ª compra "Café" (contexto próprio, commit ao final — o handler não comita, R20-B6)
        await using (var ctx1 = _fixture.CreateDbContext())
        {
            await CreatePurchasedHandler(ctx1).HandleAsync(Purchased("Café", profileId));
            await ctx1.SaveChangesAsync();
        }

        // 2ª compra "café" (casing diferente), contexto NOVO → FindOne consulta o banco (não o cache).
        await using (var ctx2 = _fixture.CreateDbContext())
        {
            await CreatePurchasedHandler(ctx2).HandleAsync(Purchased("café", profileId));
            await ctx2.SaveChangesAsync();
        }

        await using var verify = _fixture.CreateDbContext();
        var rows = await verify.PurchaseHistories.Where(h => h.ProfileId == profileId).ToListAsync();
        rows.Should().HaveCount(1, "citext torna 'Café' e 'café' o mesmo item — deve incrementar, não duplicar");
        rows[0].TimesBought.Should().Be(2);
    }

    [Fact]
    public async Task PurchaseHistory_IndiceUnico_BloqueiaDuplicataCaseInsensitivePorPerfil()
    {
        var profileId = $"ph-uniq-{Guid.NewGuid()}";
        await using var ctx = _fixture.CreateDbContext();

        ctx.PurchaseHistories.Add(new PurchaseHistory { Id = Guid.NewGuid().ToString(), Name = "Sal", ProfileId = profileId, TimesBought = 1 });
        await ctx.SaveChangesAsync();

        ctx.PurchaseHistories.Add(new PurchaseHistory { Id = Guid.NewGuid().ToString(), Name = "sal", ProfileId = profileId, TimesBought = 1 });
        var act = async () => await ctx.SaveChangesAsync();

        await act.Should().ThrowAsync<DbUpdateException>("índice único (ProfileId, Name citext) bloqueia 'Sal'/'sal' no mesmo perfil");
    }

    [Fact]
    public async Task PurchaseHistory_MesmoNomePerfisDiferentes_Coexistem()
    {
        var profileA = $"ph-a-{Guid.NewGuid()}";
        var profileB = $"ph-b-{Guid.NewGuid()}";
        await using var ctx = _fixture.CreateDbContext();

        ctx.PurchaseHistories.Add(new PurchaseHistory { Id = Guid.NewGuid().ToString(), Name = "Arroz", ProfileId = profileA, TimesBought = 1 });
        ctx.PurchaseHistories.Add(new PurchaseHistory { Id = Guid.NewGuid().ToString(), Name = "Arroz", ProfileId = profileB, TimesBought = 1 });

        var act = async () => await ctx.SaveChangesAsync();
        await act.Should().NotThrowAsync("o único é (ProfileId, Name) — perfis diferentes não colidem");
    }

    // ─────────────────────────────────────────────────────────────
    //  B7 — create nunca nasce "comprado"
    // ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task CreateShoppingItem_ComIsCheckedForjado_PersisteComoNaoComprado()
    {
        var profileId = $"b7-{Guid.NewGuid()}";
        await using var sp = IntegrationServiceProvider.Build(_fixture, profileId, out _);
        var bus = sp.GetRequiredService<IMediatorBus>();

        var forged = new ShoppingItem
        {
            Name = "Item Forjado",
            Quantity = 1,
            Unit = "un",
            IsChecked = true,                 // forjado pelo cliente
            CheckedAt = DateTime.UtcNow.AddDays(-30),
            Price = 9.99m,
            ListName = "Geral"
        };

        var created = await bus.SendAsync(new CreateShoppingItemCommand(forged));

        await using var verify = _fixture.CreateDbContext();
        var persisted = await verify.ShoppingItems.FirstAsync(s => s.Id == created.Id);
        persisted.IsChecked.Should().BeFalse("um item recém-criado não pode nascer comprado (R20-B7)");
        persisted.CheckedAt.Should().BeNull();
    }

    // ─────────────────────────────────────────────────────────────
    //  Isolamento de perfil (IDOR) via handler de query
    // ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetShoppingItemById_DeOutroPerfil_LancaForbidden()
    {
        var profileA = $"iso-a-{Guid.NewGuid()}";
        var profileB = $"iso-b-{Guid.NewGuid()}";

        string itemId;
        await using (var spA = IntegrationServiceProvider.Build(_fixture, profileA, out _))
        {
            var busA = spA.GetRequiredService<IMediatorBus>();
            var created = await busA.SendAsync(new CreateShoppingItemCommand(new ShoppingItem { Name = "Privado A", Quantity = 1, Unit = "un" }));
            itemId = created.Id!;
        }

        await using var spB = IntegrationServiceProvider.Build(_fixture, profileB, out _);
        var busB = spB.GetRequiredService<IMediatorBus>();

        var act = async () => await busB.QueryAsync(new GetShoppingItemByIdQuery(itemId));
        await act.Should().ThrowAsync<ForbiddenException>("um perfil não pode ler item de outro (IDOR)");
    }

    // ─────────────────────────────────────────────────────────────
    //  citext — e-mail é único case-insensitive
    // ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task User_EmailCasingDiferente_ViolaIndiceUnicoCitext()
    {
        var suffix = Guid.NewGuid().ToString("N").Substring(0, 8);
        await using var ctx = _fixture.CreateDbContext();
        var repo = new SqlRepository<User>(ctx);

        await repo.CreateAsync(new User { Email = $"Case.{suffix}@Test.com", PasswordHash = "h", Name = "A" });
        await ctx.SaveChangesAsync();

        await repo.CreateAsync(new User { Email = $"case.{suffix}@test.com", PasswordHash = "h", Name = "B" });
        var act = async () => await ctx.SaveChangesAsync();

        await act.Should().ThrowAsync<DbUpdateException>("Email é citext único — difere só no casing, deve colidir");
    }

    // ─────────────────────────────────────────────────────────────
    //  FinishShoppingList — restock + limpeza atômica
    // ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task FinishShoppingList_AbasteceDispensaERemoveOsMarcados()
    {
        var profileId = $"finish-{Guid.NewGuid()}";
        await using var sp = IntegrationServiceProvider.Build(_fixture, profileId, out _);
        var bus = sp.GetRequiredService<IMediatorBus>();

        var i1 = await bus.SendAsync(new CreateShoppingItemCommand(new ShoppingItem { Name = "Feijão", Quantity = 2, Unit = "kg" }));
        var i2 = await bus.SendAsync(new CreateShoppingItemCommand(new ShoppingItem { Name = "Óleo", Quantity = 1, Unit = "un" }));

        await bus.SendAsync(new FinishShoppingListCommand(null, new List<string> { i1.Id!, i2.Id! }));

        await using var verify = _fixture.CreateDbContext();
        var pantry = await verify.PantryItems.Where(p => p.ProfileId == profileId).ToListAsync();
        var shopping = await verify.ShoppingItems.Where(s => s.ProfileId == profileId).ToListAsync();

        pantry.Select(p => p.Name).Should().BeEquivalentTo(new[] { "Feijão", "Óleo" });
        shopping.Should().BeEmpty("todos os itens tinham sido marcados");
    }

    [Fact]
    public async Task FinishShoppingList_NaoMarcado_PERMANECE_naLista()
    {
        var profileId = $"finish-keep-{Guid.NewGuid()}";
        await using var sp = IntegrationServiceProvider.Build(_fixture, profileId, out _);
        var bus = sp.GetRequiredService<IMediatorBus>();

        var comprado = await bus.SendAsync(new CreateShoppingItemCommand(new ShoppingItem { Name = "Feijão", Quantity = 2, Unit = "kg" }));
        var esquecido = await bus.SendAsync(new CreateShoppingItemCommand(new ShoppingItem { Name = "Óleo", Quantity = 1, Unit = "un" }));

        await bus.SendAsync(new FinishShoppingListCommand(null, new List<string> { comprado.Id! }));

        await using var verify = _fixture.CreateDbContext();
        var shopping = await verify.ShoppingItems.Where(s => s.ProfileId == profileId).ToListAsync();
        var pantry = await verify.PantryItems.Where(p => p.ProfileId == profileId).ToListAsync();

        // D7 — revisão do comportamento antigo, que apagava a lista inteira e fazia o usuário
        // perder o que ainda não tinha comprado.
        shopping.Select(s => s.Id).Should().BeEquivalentTo(new[] { esquecido.Id });
        pantry.Should().ContainSingle().Which.Name.Should().Be("Feijão");
    }

    [Fact]
    public async Task FinishShoppingList_ComRemoveUnchecked_LimpaOEscopo()
    {
        var profileId = $"finish-drop-{Guid.NewGuid()}";
        await using var sp = IntegrationServiceProvider.Build(_fixture, profileId, out _);
        var bus = sp.GetRequiredService<IMediatorBus>();

        var comprado = await bus.SendAsync(new CreateShoppingItemCommand(new ShoppingItem { Name = "Feijão", Quantity = 2, Unit = "kg" }));
        await bus.SendAsync(new CreateShoppingItemCommand(new ShoppingItem { Name = "Óleo", Quantity = 1, Unit = "un" }));

        await bus.SendAsync(new FinishShoppingListCommand(null, new List<string> { comprado.Id! }, RemoveUnchecked: true));

        await using var verify = _fixture.CreateDbContext();
        var shopping = await verify.ShoppingItems.Where(s => s.ProfileId == profileId).ToListAsync();
        shopping.Should().BeEmpty("o usuário pediu explicitamente para remover os não marcados");
    }

    [Fact]
    public async Task FinishShoppingList_Escopado_NaoTocaItensDeOutraTag()
    {
        var profileId = $"finish-scope-{Guid.NewGuid()}";
        await using var sp = IntegrationServiceProvider.Build(_fixture, profileId, out _);
        var bus = sp.GetRequiredService<IMediatorBus>();
        var tagService = sp.GetRequiredService<ITagService>();

        var mercado = await tagService.ResolvePathAsync("mercado", profileId);
        var mercadoCarne = await tagService.ResolvePathAsync("mercado/carne", profileId);
        var farmacia = await tagService.ResolvePathAsync("farmácia", profileId);
        await sp.GetRequiredService<IUnitOfWork>().CommitAsync();

        var naSubtag = await bus.SendAsync(new CreateShoppingItemCommand(new ShoppingItem { Name = "Picanha", Quantity = 1, Unit = "kg", TagId = mercadoCarne.Id }));
        var naPrincipal = await bus.SendAsync(new CreateShoppingItemCommand(new ShoppingItem { Name = "Arroz", Quantity = 1, Unit = "kg", TagId = mercado.Id }));
        var foraDoEscopo = await bus.SendAsync(new CreateShoppingItemCommand(new ShoppingItem { Name = "Dipirona", Quantity = 1, Unit = "un", TagId = farmacia.Id }));

        // Escopo = a principal "mercado" → cobre a si mesma e a subtag, mas não a farmácia.
        await bus.SendAsync(new FinishShoppingListCommand(
            mercado.Id, new List<string> { naSubtag.Id!, naPrincipal.Id!, foraDoEscopo.Id! }));

        await using var verify = _fixture.CreateDbContext();
        var shopping = await verify.ShoppingItems.Where(s => s.ProfileId == profileId).ToListAsync();
        var pantry = await verify.PantryItems.Where(p => p.ProfileId == profileId).ToListAsync();

        shopping.Select(s => s.Name).Should().BeEquivalentTo(new[] { "Dipirona" },
            "item fora do escopo não é finalizado nem mesmo se o id vier no payload");
        pantry.Select(p => p.Name).Should().BeEquivalentTo(new[] { "Picanha", "Arroz" });
    }

    [Fact]
    public async Task FinishShoppingList_IdFantasma_NaoDuplicaNaDispensa()
    {
        var profileId = $"finish-ghost-{Guid.NewGuid()}";
        await using var sp = IntegrationServiceProvider.Build(_fixture, profileId, out _);
        var bus = sp.GetRequiredService<IMediatorBus>();

        var item = await bus.SendAsync(new CreateShoppingItemCommand(new ShoppingItem { Name = "Feijão", Quantity = 2, Unit = "kg" }));

        // Comprador A finaliza primeiro.
        await bus.SendAsync(new FinishShoppingListCommand(null, new List<string> { item.Id! }));
        // Comprador B ainda tem o item na tela (fantasma, D8) e finaliza com o mesmo id.
        await bus.SendAsync(new FinishShoppingListCommand(null, new List<string> { item.Id! }));

        await using var verify = _fixture.CreateDbContext();
        var pantry = await verify.PantryItems.Where(p => p.ProfileId == profileId).ToListAsync();

        pantry.Should().ContainSingle().Which.Quantity.Should().Be(2,
            "o id já não existe na lista — o segundo finish o ignora em vez de reabastecer de novo");
    }

    [Fact]
    public async Task FinishShoppingList_ItemJaNaDispensa_MesclaCaseInsensitive_NaoDuplica()
    {
        var profileId = $"finish-merge-{Guid.NewGuid()}";

        // Dispensa já tem "Arroz" (qty 100) — nome com casing diferente do item de compras.
        await using (var seed = _fixture.CreateDbContext())
        {
            seed.PantryItems.Add(new PantryItem { Id = Guid.NewGuid().ToString(), Name = "Arroz", Quantity = 100, Unit = "g", ProfileId = profileId });
            await seed.SaveChangesAsync();
        }

        await using var sp = IntegrationServiceProvider.Build(_fixture, profileId, out _);
        var bus = sp.GetRequiredService<IMediatorBus>();
        var item = await bus.SendAsync(new CreateShoppingItemCommand(new ShoppingItem { Name = "arroz", Quantity = 50, Unit = "g" }));

        await bus.SendAsync(new FinishShoppingListCommand(null, new List<string> { item.Id! }));

        await using var verify = _fixture.CreateDbContext();
        var pantry = await verify.PantryItems.Where(p => p.ProfileId == profileId).ToListAsync();
        pantry.Should().HaveCount(1, "deve mesclar na linha existente, não criar uma nova");
        pantry[0].Quantity.Should().Be(150);
    }

    // ─────────────────────────────────────────────────────────────
    //  Tradução de query no Postgres REAL — o provider InMemory dos UnitTests avalia LINQ em
    //  memória e NÃO valida a geração de SQL; queries que passam lá podem estourar aqui.
    // ─────────────────────────────────────────────────────────────

    // GetSmartShoppingSuggestions faz GroupBy + OrderByDescending().Select().FirstOrDefault()
    // aninhado — padrão que o EF Core pode não traduzir para SQL. Este é o alvo principal.
    [Fact]
    public async Task GetSmartSuggestions_ComGroupByAninhado_TraduzParaSql_ERanqueia()
    {
        var profileId = $"smart-{Guid.NewGuid()}";
        await using (var seed = _fixture.CreateDbContext())
        {
            seed.PurchaseHistories.Add(new PurchaseHistory { Id = Guid.NewGuid().ToString(), Name = "Leite", ProfileId = profileId, TimesBought = 5, LastBoughtAt = DateTime.UtcNow.AddDays(-2) });
            seed.ShoppingItems.Add(new ShoppingItem { Id = Guid.NewGuid().ToString(), Name = "Leite", Quantity = 1, Unit = "L", Price = 4.50m, IsChecked = true, CheckedAt = DateTime.UtcNow.AddDays(-2), ProfileId = profileId });
            await seed.SaveChangesAsync();
        }

        await using var sp = IntegrationServiceProvider.Build(_fixture, profileId, out _);
        var bus = sp.GetRequiredService<IMediatorBus>();

        var result = await bus.QueryAsync(new GetSmartShoppingSuggestionsQuery(15));

        result.Should().ContainSingle(s => s.Name == "Leite");
        result.First(s => s.Name == "Leite").EstimatedPrice.Should().Be(4.50m);
    }

    [Fact]
    public async Task GetShoppingSuggestions_MultiFonte_TraduzParaSql()
    {
        var profileId = $"sugg-{Guid.NewGuid()}";
        // Nome DISTINTO do catálogo semeado (BaseIngredient/CommercialProduct) para isolar a fonte.
        var termo = "Zzxproduto";
        await using (var seed = _fixture.CreateDbContext())
        {
            seed.PurchaseHistories.Add(new PurchaseHistory { Id = Guid.NewGuid().ToString(), Name = $"{termo} Especial", ProfileId = profileId, TimesBought = 3, LastBoughtAt = DateTime.UtcNow.AddDays(-1) });
            await seed.SaveChangesAsync();
        }

        await using var sp = IntegrationServiceProvider.Build(_fixture, profileId, out _);
        var bus = sp.GetRequiredService<IMediatorBus>();

        var result = await bus.QueryAsync(new GetShoppingSuggestionsQuery("zzxproduto"));

        // A query multi-fonte traduz para SQL e retorna a sugestão do histórico do perfil.
        result.Should().Contain(s => s.Name == $"{termo} Especial");
    }

    [Fact]
    public async Task GetMonthlyExpenses_TraduzParaSql_ERetornaSerie()
    {
        var profileId = $"monthly-{Guid.NewGuid()}";
        await using (var seed = _fixture.CreateDbContext())
        {
            // O gráfico mensal também passou a somar registros de compra, não itens marcados.
            seed.PurchaseRecords.Add(new PurchaseRecord
            {
                Id = Guid.NewGuid().ToString(),
                ProfileId = profileId,
                PurchasedAt = DateTime.UtcNow.AddDays(-5),
                TotalSpent = 20,
                Items = new List<PurchaseRecordItem>
                {
                    new() { Name = "X", Quantity = 2, Unit = "un", Price = 10m, WasPlanned = true },
                },
            });
            await seed.SaveChangesAsync();
        }

        await using var sp = IntegrationServiceProvider.Build(_fixture, profileId, out _);
        var bus = sp.GetRequiredService<IMediatorBus>();

        var result = await bus.QueryAsync(new GetMonthlyExpensesQuery(6));

        result.Should().HaveCount(6, "série completa dos últimos 6 meses");
        result.Sum(m => m.TotalSpent).Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task GetShoppingExpenses_TraduzParaSql()
    {
        var profileId = $"exp-{Guid.NewGuid()}";
        await using (var seed = _fixture.CreateDbContext())
        {
            seed.PurchaseRecords.Add(new PurchaseRecord
            {
                Id = Guid.NewGuid().ToString(),
                ProfileId = profileId,
                PurchasedAt = DateTime.UtcNow.AddDays(-1),
                TotalSpent = 7,
                Items = new List<PurchaseRecordItem>
                {
                    new() { Name = "Y", Quantity = 1, Unit = "un", Price = 7m, WasPlanned = true },
                },
            });
            await seed.SaveChangesAsync();
        }

        await using var sp = IntegrationServiceProvider.Build(_fixture, profileId, out _);
        var bus = sp.GetRequiredService<IMediatorBus>();

        var result = await bus.QueryAsync(new GetShoppingExpensesQuery(DateTime.UtcNow.AddDays(-30), DateTime.UtcNow));

        result.TotalSpent.Should().BeGreaterThan(0);
        result.Records.Should().ContainSingle(r => r.Items.Any(i => i.Name == "Y"));
    }

    // ─────────────────────────────────────────────────────────────
    //  Registro de compra — o histórico sobrevive à finalização (Fase 3)
    // ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task FinishShoppingList_GravaORegistroDeCompra_EOGastoSobreviveAoDelete()
    {
        var profileId = $"record-{Guid.NewGuid()}";
        await using var sp = IntegrationServiceProvider.Build(_fixture, profileId, out _);
        var bus = sp.GetRequiredService<IMediatorBus>();

        var leite = await bus.SendAsync(new CreateShoppingItemCommand(
            new ShoppingItem { Name = "Leite", Quantity = 2, Unit = "L", Price = 5m }));
        await bus.SendAsync(new CreateShoppingItemCommand(
            new ShoppingItem { Name = "Pão", Quantity = 1, Unit = "un", Price = 8m }));

        await bus.SendAsync(new FinishShoppingListCommand(null, new List<string> { leite.Id! }));

        var result = await bus.QueryAsync(new GetShoppingExpensesQuery(DateTime.UtcNow.AddDays(-1), DateTime.UtcNow));

        // O item comprado já não existe na tabela de compras — antes o gasto sumia com ele.
        await using var verify = _fixture.CreateDbContext();
        (await verify.ShoppingItems.AnyAsync(s => s.Id == leite.Id)).Should().BeFalse();

        result.Records.Should().ContainSingle();
        result.TotalSpent.Should().BeApproximately(10.0, 0.001); // 5 × 2
        result.Records[0].Items.Should().ContainSingle().Which.Name.Should().Be("Leite");
    }

    [Fact]
    public async Task FinishShoppingList_SemItensMarcados_NaoGravaRegistroVazio()
    {
        var profileId = $"record-empty-{Guid.NewGuid()}";
        await using var sp = IntegrationServiceProvider.Build(_fixture, profileId, out _);
        var bus = sp.GetRequiredService<IMediatorBus>();

        await bus.SendAsync(new CreateShoppingItemCommand(new ShoppingItem { Name = "Pão", Quantity = 1, Unit = "un" }));
        await bus.SendAsync(new FinishShoppingListCommand(null, new List<string>()));

        await using var verify = _fixture.CreateDbContext();
        (await verify.PurchaseRecords.AnyAsync(r => r.ProfileId == profileId)).Should().BeFalse();
    }

    [Fact]
    public async Task PurchaseRecord_ItensSobrevivemAoRoundTripNoPostgres()
    {
        var profileId = $"record-json-{Guid.NewGuid()}";
        await using var sp = IntegrationServiceProvider.Build(_fixture, profileId, out _);
        var bus = sp.GetRequiredService<IMediatorBus>();

        var item = await bus.SendAsync(new CreateShoppingItemCommand(
            new ShoppingItem { Name = "Café", Quantity = 0.5, Unit = "kg", Price = 21.90m }));
        await bus.SendAsync(new FinishShoppingListCommand(null, new List<string> { item.Id! }));

        // Os itens vão para uma coluna `text` via converter JSON — este é o caminho real de
        // ida e volta, incluindo o decimal do preço.
        await using var verify = _fixture.CreateDbContext();
        var record = await verify.PurchaseRecords.SingleAsync(r => r.ProfileId == profileId);
        var saved = record.Items.Should().ContainSingle().Subject;
        saved.Name.Should().Be("Café");
        saved.Quantity.Should().Be(0.5);
        saved.Price.Should().Be(21.90m);
        saved.WasPlanned.Should().BeTrue();
        saved.SourceShoppingItemId.Should().Be(item.Id);
    }

    // Recipe.Tags é text[] nativo no Postgres — o matching por tag exercita operadores de array.
    [Fact]
    public async Task GetRecipesByTags_ArrayPostgres_TraduzParaSql()
    {
        var profileId = $"tags-{Guid.NewGuid()}";
        await using (var seed = _fixture.CreateDbContext())
        {
            seed.Recipes.Add(new Recipe
            {
                Id = Guid.NewGuid().ToString(),
                Title = "Salada Vegana",
                Description = "d",
                ProfileId = profileId,
                Tags = new List<string> { "vegano", "salada" },
                Ingredients = new List<Ingredient> { new() { Name = "alface", Quantity = 1, Unit = "un" } },
                Servings = 1
            });
            await seed.SaveChangesAsync();
        }

        await using var sp = IntegrationServiceProvider.Build(_fixture, profileId, out _);
        var bus = sp.GetRequiredService<IMediatorBus>();

        var result = await bus.QueryAsync(new GetRecipesByTagsQuery(new List<string> { "vegano" }));

        result.Should().Contain(r => r.Title == "Salada Vegana");
    }

    // ─────────────────────────────────────────────────────────────
    //  Precisão de dinheiro (numeric(12,2)) — R Price double→decimal
    // ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task ShoppingItem_Price_ArredondaParaDuasCasasNoBanco()
    {
        var profileId = $"price-{Guid.NewGuid()}";
        string id = Guid.NewGuid().ToString();
        await using (var seed = _fixture.CreateDbContext())
        {
            // 12.999 não cabe em numeric(12,2) — o Postgres arredonda para 13.00.
            seed.ShoppingItems.Add(new ShoppingItem { Id = id, Name = "Preciso", Quantity = 1, Unit = "un", Price = 12.999m, ProfileId = profileId });
            await seed.SaveChangesAsync();
        }

        await using var verify = _fixture.CreateDbContext();
        var item = await verify.ShoppingItems.FirstAsync(s => s.Id == id);
        item.Price.Should().Be(13.00m, "numeric(12,2) arredonda para 2 casas");
    }

    // ─────────────────────────────────────────────────────────────
    //  DietLog — índice único por (perfil, dia) + upsert idempotente (R21-B1)
    // ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task DietLog_IndiceUnico_BloqueiaDoisDiariosNoMesmoDia()
    {
        var profileId = $"diet-uniq-{Guid.NewGuid()}";
        var day = DateTime.SpecifyKind(new DateTime(2026, 5, 10), DateTimeKind.Utc);
        await using var ctx = _fixture.CreateDbContext();

        ctx.DietLogs.Add(new DietLog { Id = Guid.NewGuid().ToString(), ProfileId = profileId, Date = day });
        await ctx.SaveChangesAsync();

        ctx.DietLogs.Add(new DietLog { Id = Guid.NewGuid().ToString(), ProfileId = profileId, Date = day });
        var act = async () => await ctx.SaveChangesAsync();

        await act.Should().ThrowAsync<DbUpdateException>("índice único (ProfileId, Date) impede duas linhas no mesmo dia");
    }

    [Fact]
    public async Task DietLogWriter_UpsertDuasVezesMesmoDia_AtualizaUmaLinha()
    {
        var profileId = $"diet-upsert-{Guid.NewGuid()}";
        var userContext = new Mock<IUserContext>();
        // Diário é dado PESSOAL (R23-D1): o escopo é o UserId, não o perfil ativo da casa.
        userContext.Setup(u => u.UserId).Returns(profileId);
        var day = new DateTime(2026, 6, 1);

        await using (var ctx1 = _fixture.CreateDbContext())
        {
            var writer = new HomeSync.Api.Features.Diet.Services.DietLogWriter(new DietLogRepository(ctx1), userContext.Object);
            await writer.UpsertAsync(new DietLog { Date = day, Entries = new List<DietEntry> { new() { Title = "Café", Quantity = 1, Unit = "un" } } });
            await ctx1.SaveChangesAsync();
        }

        await using (var ctx2 = _fixture.CreateDbContext())
        {
            var writer = new HomeSync.Api.Features.Diet.Services.DietLogWriter(new DietLogRepository(ctx2), userContext.Object);
            await writer.UpsertAsync(new DietLog { Date = day, Entries = new List<DietEntry> { new() { Title = "Café" }, new() { Title = "Pão" } } });
            await ctx2.SaveChangesAsync();
        }

        await using var verify = _fixture.CreateDbContext();
        var rows = await verify.DietLogs.Where(d => d.ProfileId == profileId).ToListAsync();
        rows.Should().HaveCount(1, "upsert por dia atualiza a linha existente");
        rows[0].Entries.Should().HaveCount(2);
    }

    // ─────────────────────────────────────────────────────────────
    //  Crowdsource idempotente sob concorrência (R21-B2)
    // ─────────────────────────────────────────────────────────────

    private sealed class TestDbContextFactory : IDbContextFactory<AppDbContext>
    {
        private readonly string _conn;
        public TestDbContextFactory(string conn) => _conn = conn;
        public AppDbContext CreateDbContext()
            => new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_conn).Options);
    }

    [Fact]
    public async Task Crowdsource_ConcorrenteMesmoBarcode_NaoLanca_UmaLinhaNoCatalogo()
    {
        var barcode = "789" + Guid.NewGuid().ToString("N").Substring(0, 9); // 12 dígitos-ish únicos
        var factory = new TestDbContextFactory(_fixture.ConnectionString);
        var engine = new MacronutrientEngine(
            System.Array.Empty<HomeSync.Api.Services.NutritionProviders.INutritionProvider>(),
            factory,
            NullLogger<MacronutrientEngine>.Instance);

        var macros = new Macros { Calories = 100, Carbs = 10, Proteins = 5, Fats = 2 };

        // Dois cadastros do MESMO barcode inédito quase simultâneos: o perdedor da corrida viola o
        // índice único e deve ser tratado idempotentemente (re-lê e devolve), sem estourar 500.
        var t1 = engine.CrowdsourceProductAsync(barcode, "Produto X", "Marca", macros, "prof-1");
        var t2 = engine.CrowdsourceProductAsync(barcode, "Produto X", "Marca", macros, "prof-2");
        var act = async () => await Task.WhenAll(t1, t2);

        await act.Should().NotThrowAsync();

        await using var verify = _fixture.CreateDbContext();
        var count = await verify.CommercialProducts.CountAsync(p => p.Barcode == barcode);
        count.Should().Be(1, "só uma linha por barcode no catálogo (idempotente)");
    }
}
