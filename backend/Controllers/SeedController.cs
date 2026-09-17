using HomeSync.Api.Models;
using HomeSync.Api.Services;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Features.Auth;
using HomeSync.Api.Features.Pantry;
using HomeSync.Api.Features.Diet;
using HomeSync.Api.Features.Recipes;
using HomeSync.Api.Features.Auth.Commands;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace HomeSync.Api.Controllers;

public class SeedController : BaseApiController
{
    private readonly IMediatorBus _mediator;
    private readonly Architecture.Security.DevAuthOptions _devAuth;

    public SeedController(
        IMediatorBus mediator,
        Microsoft.Extensions.Options.IOptions<Architecture.Security.DevAuthOptions> devAuth)
    {
        _mediator = mediator;
        _devAuth = devAuth.Value;
    }

    /// <summary>
    /// Alimenta (seeds) o banco de dados com registros mock de exemplo para perfis, despensa, receitas e diário de dieta.
    /// </summary>
    /// <response code="200">Banco de dados populado com sucesso.</response>
    [HttpPost]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Seed()
    {
        // R22-S4: o seed ESCREVE no banco. Antes qualquer um chamava anonimamente em Development —
        // e como o docker-compose base roda em Development atrás do túnel ngrok, isso era escrita
        // anônima vinda da internet. Agora anônimo exige a flag opt-in; caso contrário, SystemAdmin.
        if (!_devAuth.AllowAnonymousSeed && !User.IsInRole(Roles.SystemAdmin))
            throw new Exceptions.ForbiddenException("error.seedingNotAllowed");

        // 1. Criar Perfil de Exemplo se não houver
        var profiles = await _mediator.QueryAsync(new GetAllProfilesQuery());
        UserProfile userProfile;
        if (profiles.Count == 0)
        {
            userProfile = new UserProfile
            {
                Name = "Chef Luiz"
            };
            userProfile = await _mediator.SendAsync(new CreateProfileCommand(userProfile));
        }
        else
        {
            userProfile = profiles[0];
        }

        var profileId = userProfile.Id;
        HttpContext.Request.Headers["X-Active-Profile-Id"] = profileId;

        // 2. Adicionar Itens na Dispensa
        var pantryItems = await _mediator.QueryAsync(new GetPantryItemsQuery());
        if (pantryItems.Count == 0)
        {
            await _mediator.SendAsync(new CreatePantryItemCommand(new PantryItem
            {
                Name = "leite condensado",
                Quantity = 800,
                Unit = "g",
                ExpirationDate = DateTime.UtcNow.AddDays(15),
                Price = 12.50m,
                ProfileId = profileId,
                MacrosPer100 = new Macros { Calories = 325, Carbs = 54.4, Proteins = 7.9, Fats = 8.7 }
            }));

            await _mediator.SendAsync(new CreatePantryItemCommand(new PantryItem
            {
                Name = "leite",
                Quantity = 1000,
                Unit = "ml",
                ExpirationDate = DateTime.UtcNow.AddDays(3),
                Price = 4.80m,
                ProfileId = profileId,
                MacrosPer100 = new Macros { Calories = 60, Carbs = 4.7, Proteins = 3.2, Fats = 3.2 }
            }));

            await _mediator.SendAsync(new CreatePantryItemCommand(new PantryItem
            {
                Name = "whey protein",
                Quantity = 900,
                Unit = "g",
                ExpirationDate = DateTime.UtcNow.AddDays(180),
                Price = 120.00m,
                ProfileId = profileId,
                MacrosPer100 = new Macros { Calories = 380, Carbs = 8.0, Proteins = 80.0, Fats = 6.0 }
            }));

            await _mediator.SendAsync(new CreatePantryItemCommand(new PantryItem
            {
                Name = "manteiga",
                Quantity = 200,
                Unit = "g",
                ExpirationDate = DateTime.UtcNow.AddDays(45),
                Price = 9.90m,
                ProfileId = profileId,
                MacrosPer100 = new Macros { Calories = 717, Carbs = 0.1, Proteins = 0.9, Fats = 81.0 }
            }));
        }

        // 3. Adicionar Receitas
        var recipesResult = await _mediator.QueryAsync(new GetAllRecipesQuery());
        if (recipesResult.Items.Count == 0)
        {
            await _mediator.SendAsync(new CreateRecipeCommand(new Recipe
            {
                Title = "Brigadeiro Gourmet Fit",
                Description = "Um doce tradicional de brigadeiro feito com whey protein para matar a vontade sem sair da dieta.",
                PrepTime = 15,
                Servings = 4,
                Category = "Sobremesa",
                ImageUrl = "https://images.unsplash.com/photo-1541783245831-57d6fb0926d3?q=80&w=600",
                Tags = new List<string> { "Proteico", "Doce", "Sobremesa" },
                ProfileId = profileId,
                Ingredients = new List<Ingredient>
                {
                    new Ingredient { Name = "leite condensado", Quantity = 200, Unit = "g", MacrosPer100 = new Macros { Calories = 325, Carbs = 54.4, Proteins = 7.9, Fats = 8.7 } },
                    new Ingredient { Name = "manteiga", Quantity = 15, Unit = "g", MacrosPer100 = new Macros { Calories = 717, Carbs = 0.1, Proteins = 0.9, Fats = 81.0 } },
                    new Ingredient { Name = "whey protein", Quantity = 30, Unit = "g", MacrosPer100 = new Macros { Calories = 380, Carbs = 8.0, Proteins = 80.0, Fats = 6.0 } }
                },
                Steps = new List<string>
                {
                    "Em uma panela antiaderente, adicione o leite condensado e a manteiga.",
                    "Mexa em fogo baixo até começar a engrossar.",
                    "Desligue o fogo, misture o Whey Protein até obter uma massa lisa.",
                    "Transfira para um prato untado, deixe esfriar por 30 minutos e enrole."
                }
            }));

            await _mediator.SendAsync(new CreateRecipeCommand(new Recipe
            {
                Title = "Shake de Banana Anabólico",
                Description = "Ótima refeição pré ou pós treino rica em carboidratos complexos e proteínas.",
                PrepTime = 5,
                Servings = 1,
                Category = "Café da Manhã",
                ImageUrl = "https://images.unsplash.com/photo-1553530666-ba11a7da3888?q=80&w=600",
                Tags = new List<string> { "Rápido", "Proteico", "Bebidas" },
                ProfileId = profileId,
                Ingredients = new List<Ingredient>
                {
                    new Ingredient { Name = "leite", Quantity = 250, Unit = "ml", MacrosPer100 = new Macros { Calories = 60, Carbs = 4.7, Proteins = 3.2, Fats = 3.2 } },
                    new Ingredient { Name = "whey protein", Quantity = 30, Unit = "g", MacrosPer100 = new Macros { Calories = 380, Carbs = 8.0, Proteins = 80.0, Fats = 6.0 } }
                },
                Steps = new List<string>
                {
                    "Adicione o leite e a banana congelada no liquidificador.",
                    "Coloque o whey protein sabor baunilha.",
                    "Bata na velocidade máxima por 1 minuto e sirva gelado."
                }
            }));
        }

        // 4. Adicionar Diário de Dieta para Hoje
        var today = DateTime.UtcNow.Date;
        var diet = await _mediator.QueryAsync(new GetDietLogByDateQuery(today));
        if (diet == null)
        {
            await _mediator.SendAsync(new UpsertDietLogCommand(new DietLog
            {
                Date = today,
                CalorieGoal = 2000,
                CarbGoal = 220,
                ProteinGoal = 150,
                FatGoal = 60,
                ProfileId = profileId,
                Entries = new List<DietEntry>
                {
                    new DietEntry
                    {
                        EntryType = "product",
                        Title = "Whey Protein Isolado",
                        Quantity = 30,
                        Unit = "g",
                        Time = "08:30",
                        Macros = new Macros { Calories = 114, Carbs = 2.4, Proteins = 24.0, Fats = 1.8 }
                    },
                    new DietEntry
                    {
                        EntryType = "recipe",
                        Title = "Shake de Banana Anabólico",
                        Quantity = 1,
                        Unit = "porção",
                        Time = "10:00",
                        Macros = new Macros { Calories = 264, Carbs = 14.15, Proteins = 32.0, Fats = 11.2 }
                    }
                }
            }));
        }

        return Ok(new { Message = "Banco de dados populado com dados mocks de teste com sucesso!" });
    }
}
