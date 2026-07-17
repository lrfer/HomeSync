using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Exceptions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HomeSync.Api.Services;

public class GeminiService : IAiAssistantService
{
    private const string DefaultModel = "gemini-3.5-flash";

    private readonly IConfiguration _config;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IUserContext _userContext;
    private readonly ILogger<GeminiService> _logger;
    private readonly IHostEnvironment _env;

    public GeminiService(
        IConfiguration config,
        IHttpClientFactory httpClientFactory,
        IUserContext userContext,
        ILogger<GeminiService> logger,
        IHostEnvironment env)
    {
        _config = config;
        _httpClientFactory = httpClientFactory;
        _userContext = userContext;
        _logger = logger;
        _env = env;
    }

    private string GetApiKey()
    {
        string apiKey = Environment.GetEnvironmentVariable("GOOGLE_API_KEY") ?? _config["Google:ApiKey"] ?? "";
        return (string.IsNullOrWhiteSpace(apiKey) || apiKey == "YOUR_API_KEY_HERE") ? "" : apiKey;
    }

    private string GetModelUrl()
    {
        var model = _config["Google:Model"];
        if (string.IsNullOrWhiteSpace(model)) model = DefaultModel;
        return $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent";
    }

    // R19-A3: dados de OCR fabricados (mock) só em Development ou com flag explícita.
    // Em produção, falha de IA vira 503 — o usuário nunca recebe um cupom/produto inventado
    // apresentado como se tivesse sido lido da imagem real.
    private bool MockAllowed => _env.IsDevelopment() || _config.GetValue<bool>("Google:AllowMockFallback");

    /// <summary>Retorna null quando o mock é permitido (caller usa fallback); senão falha com 503.</summary>
    private string? FailOrNull(string operationName)
    {
        if (MockAllowed)
        {
            _logger.LogWarning("Gemini indisponível em {Operation} — usando mock (ambiente de desenvolvimento).", operationName);
            return null;
        }
        throw new ServiceUnavailableException("error.aiServiceUnavailable");
    }

    private async Task<HttpResponseMessage> PostWithRetryAsync(HttpClient client, string url, string apiKey, string jsonBody, CancellationToken cancellationToken)
    {
        int maxRetries = 3;
        int delayMs = 500;
        HttpResponseMessage? response = null;

        for (int attempt = 1; attempt <= maxRetries + 1; attempt++)
        {
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                // HttpRequestMessage não pode ser reutilizado entre tentativas — um novo por attempt.
                // Header por request (em vez de mutar DefaultRequestHeaders do client).
                using var request = new HttpRequestMessage(HttpMethod.Post, url)
                {
                    Content = new StringContent(jsonBody, Encoding.UTF8, "application/json")
                };
                request.Headers.Add("x-goog-api-key", apiKey);
                response = await client.SendAsync(request, cancellationToken);

                if (response.IsSuccessStatusCode)
                {
                    return response;
                }

                int statusCode = (int)response.StatusCode;
                bool isRetryable = statusCode == 429 || (statusCode >= 500 && statusCode < 600);

                if (!isRetryable || attempt == maxRetries + 1)
                {
                    return response;
                }

                _logger.LogWarning("Resposta HTTP {StatusCode} na tentativa {Attempt} do Gemini. Retentando em {Delay}ms...", statusCode, attempt, delayMs);
            }
            catch (Exception ex) when (attempt <= maxRetries && (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested))
            {
                _logger.LogWarning("Falha de rede/conexão ou Timeout na tentativa {Attempt} do Gemini: {Message}. Retentando em {Delay}ms...", attempt, ex.Message, delayMs);
            }

            if (attempt <= maxRetries)
            {
                await Task.Delay(delayMs, cancellationToken);
            }
            delayMs *= 2;
        }

        return response ?? new HttpResponseMessage(System.Net.HttpStatusCode.ServiceUnavailable);
    }

    private static object[] BuildImageParts(string prompt, string base64Image) => new object[]
    {
        new { text = prompt },
        new { inlineData = new { mimeType = "image/jpeg", data = base64Image } }
    };

    /// <summary>
    /// Executa uma chamada generateContent com responseSchema JSON e retorna o texto do
    /// primeiro candidato — ou null quando indisponível E o mock é permitido (R19-C1:
    /// boilerplate de chave/retry/parse compartilhado pelos 4 fluxos).
    /// </summary>
    private async Task<string?> CallGeminiJsonAsync(object[] parts, object responseSchema, string operationName, CancellationToken cancellationToken)
    {
        string apiKey = GetApiKey();
        if (string.IsNullOrEmpty(apiKey))
        {
            return FailOrNull(operationName);
        }

        try
        {
            var client = _httpClientFactory.CreateClient("Gemini");
            var geminiRequest = new
            {
                contents = new[] { new { parts } },
                generationConfig = new
                {
                    responseMimeType = "application/json",
                    responseSchema
                }
            };

            var response = await PostWithRetryAsync(client, GetModelUrl(), apiKey, JsonSerializer.Serialize(geminiRequest), cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("Gemini retornou HTTP {StatusCode} em {Operation}.", (int)response.StatusCode, operationName);
                return FailOrNull(operationName);
            }

            var geminiJson = await response.Content.ReadAsStringAsync(cancellationToken);
            using var geminiDoc = JsonDocument.Parse(geminiJson);
            var candidates = geminiDoc.RootElement.GetProperty("candidates");
            if (candidates.GetArrayLength() == 0)
            {
                return FailOrNull(operationName);
            }

            return candidates[0].GetProperty("content").GetProperty("parts")[0].GetProperty("text").GetString();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Cancelamento do usuário: propaga — jamais degradar para mock (R19-A3).
            throw;
        }
        catch (HttpResponseException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro na chamada Gemini ({Operation}): {Message}", operationName, ex.Message);
            return FailOrNull(operationName);
        }
    }

    private T? DeserializeOrNull<T>(string? text, string operationName) where T : class
    {
        if (string.IsNullOrEmpty(text)) return null;
        try
        {
            return JsonSerializer.Deserialize<T>(text, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }
        catch (JsonException ex)
        {
            _logger.LogError(ex, "Resposta do Gemini não é o JSON esperado ({Operation}).", operationName);
            return null;
        }
    }

    public async Task<List<NfceItem>> ParseReceiptOcrAsync(string base64Image, CancellationToken cancellationToken = default)
    {
        var prompt =
            "Você é um assistente especialista em compras. Analise a imagem deste cupom fiscal/recibo de compras e extraia todos os itens listados nela.\n\n" +
            "Cada item extraído deve obedecer estritamente aos seguintes critérios:\n" +
            "- Nome do produto limpo, removendo sufixos promocionais inúteis (ex: 'ABACATE EXTRA' -> 'Abacate', mas preserve 'AÇAÍ TROPICAL MIX BALDE 2kg').\n" +
            "- Quantidade comprada como decimal.\n" +
            "- Unidade de medida.\n" +
            "- Preço unitário.\n" +
            "- Uma lista de categorias/tags relevantes (ex: ['hortifruti', 'frutas']).";

        var responseSchema = new
        {
            type = "ARRAY",
            items = new
            {
                type = "OBJECT",
                properties = new
                {
                    name = new { type = "STRING" },
                    quantity = new { type = "NUMBER" },
                    unit = new { type = "STRING" },
                    price = new { type = "NUMBER" },
                    tags = new
                    {
                        type = "ARRAY",
                        items = new { type = "STRING" }
                    }
                },
                required = new[] { "name", "quantity", "unit", "price", "tags" }
            }
        };

        var text = await CallGeminiJsonAsync(BuildImageParts(prompt, base64Image), responseSchema, nameof(ParseReceiptOcrAsync), cancellationToken);
        var parsed = DeserializeOrNull<List<NfceItem>>(text, nameof(ParseReceiptOcrAsync));
        if (parsed != null) return parsed;
        if (!MockAllowed) throw new ServiceUnavailableException("error.aiServiceUnavailable");
        return MockReceiptItems();
    }

    public async Task<PantryOcrResponse> ParseProductOcrAsync(string base64Image, CancellationToken cancellationToken = default)
    {
        var prompt =
            "Você é um assistente especialista em nutrição e compras. Analise a imagem deste produto ou de sua tabela nutricional e extraia os detalhes nutricionais e informações de mapeamento em um JSON estruturado.\n\n" +
            "O JSON deve conter exatamente estes campos:\n" +
            "- 'name': nome limpo e padronizado do produto (ex: 'Açaí Tropical Mix' em vez de 'ACAITROPICALMIXBALDE').\n" +
            "- 'barcode': código de barras / EAN de 13 dígitos (se encontrado, ou null).\n" +
            "- 'unit': unidade base padrão do produto, sendo obrigatoriamente 'g' (para sólidos/pós) ou 'ml' (para líquidos).\n" +
            "- 'matchPatterns': uma lista de 2 a 4 strings contendo variações de nomes ou termos comuns que aparecem em notas fiscais para este produto (ex: ['acai tropical', 'mix balde 2kg']).\n" +
            "- 'portionSize': tamanho EXATO da porção de referência declarada na embalagem como número (ex: 20 para '20g', 30 para '30ml'). Se a tabela nutricional não especificar porção, retorne 100.\n" +
            "- 'macros': um objeto contendo os macronutrientes referentes à porção declarada acima (NÃO calcule nem normalize — extraia os valores exatamente como estão na embalagem):\n" +
            "  - 'calories': calorias em kcal para a porção declarada (double).\n" +
            "  - 'carbs': carboidratos em gramas para a porção declarada (double).\n" +
            "  - 'protein': proteínas em gramas para a porção declarada (double).\n" +
            "  - 'fat': gorduras em gramas para a porção declarada (double).";

        var responseSchema = new
        {
            type = "OBJECT",
            properties = new
            {
                name = new { type = "STRING" },
                barcode = new { type = "STRING" },
                unit = new { type = "STRING" },
                matchPatterns = new
                {
                    type = "ARRAY",
                    items = new { type = "STRING" }
                },
                portionSize = new { type = "NUMBER" },
                macros = new
                {
                    type = "OBJECT",
                    properties = new
                    {
                        calories = new { type = "NUMBER" },
                        carbs = new { type = "NUMBER" },
                        protein = new { type = "NUMBER" },
                        fat = new { type = "NUMBER" }
                    },
                    required = new[] { "calories", "carbs", "protein", "fat" }
                }
            },
            required = new[] { "name", "unit", "matchPatterns", "portionSize", "macros" }
        };

        var text = await CallGeminiJsonAsync(BuildImageParts(prompt, base64Image), responseSchema, nameof(ParseProductOcrAsync), cancellationToken);
        var parsed = DeserializeOrNull<PantryOcrResponse>(text, nameof(ParseProductOcrAsync));
        if (parsed != null)
        {
            // Normalizar macros para base 100g/ml usando aritmética determinística em C#
            double portion = parsed.PortionSize > 0 ? parsed.PortionSize : 100;
            if (Math.Abs(portion - 100) > 0.01 && parsed.Macros != null)
            {
                double factor = 100.0 / portion;
                parsed.Macros.Calories = Math.Round(parsed.Macros.Calories * factor, 1);
                parsed.Macros.Carbs    = Math.Round(parsed.Macros.Carbs    * factor, 1);
                parsed.Macros.Protein  = Math.Round(parsed.Macros.Protein  * factor, 1);
                parsed.Macros.Fat      = Math.Round(parsed.Macros.Fat      * factor, 1);
            }
            return parsed;
        }

        if (!MockAllowed) throw new ServiceUnavailableException("error.aiServiceUnavailable");
        return MockProductOcr();
    }

    public async Task<NutritionOcrResponse> ParseNutritionOcrAsync(string base64Image, CancellationToken cancellationToken = default)
    {
        var prompt =
            "Você é um assistente especialista em nutrição. Analise a imagem desta tabela nutricional e extraia as informações em um JSON estruturado.\n\n" +
            "O JSON deve conter exatamente estes campos:\n" +
            "- 'name': nome do alimento ou produto (string).\n" +
            "- 'unit': unidade de referência da tabela, sendo obrigatoriamente 'g' (sólidos) ou 'ml' (líquidos).\n" +
            "- 'portionSize': tamanho EXATO da porção de referência declarada na embalagem como número (ex: 20 para '20g'). Se não especificado, retorne 100.\n" +
            "- 'macros': objeto com os macronutrientes referentes à porção declarada acima (NÃO normalize — extraia os valores exatamente como estão na embalagem):\n" +
            "  - 'calories': calorias em kcal para a porção declarada (double).\n" +
            "  - 'carbs': carboidratos em gramas para a porção declarada (double).\n" +
            "  - 'proteins': proteínas em gramas para a porção declarada (double).\n" +
            "  - 'fats': gorduras totais em gramas para a porção declarada (double).";

        var responseSchema = new
        {
            type = "OBJECT",
            properties = new
            {
                name = new { type = "STRING" },
                unit = new { type = "STRING" },
                portionSize = new { type = "NUMBER" },
                macros = new
                {
                    type = "OBJECT",
                    properties = new
                    {
                        calories = new { type = "NUMBER" },
                        carbs = new { type = "NUMBER" },
                        proteins = new { type = "NUMBER" },
                        fats = new { type = "NUMBER" }
                    },
                    required = new[] { "calories", "carbs", "proteins", "fats" }
                }
            },
            required = new[] { "name", "unit", "portionSize", "macros" }
        };

        var text = await CallGeminiJsonAsync(BuildImageParts(prompt, base64Image), responseSchema, nameof(ParseNutritionOcrAsync), cancellationToken);
        var parsed = DeserializeOrNull<NutritionOcrResponse>(text, nameof(ParseNutritionOcrAsync));
        if (parsed != null && !string.IsNullOrEmpty(parsed.Name))
        {
            // Normalizar macros para base 100g/ml usando aritmética determinística em C#
            double portion = parsed.PortionSize > 0 ? parsed.PortionSize : 100;
            if (Math.Abs(portion - 100) > 0.01 && parsed.Macros != null)
            {
                double factor = 100.0 / portion;
                parsed.Macros.Calories = Math.Round(parsed.Macros.Calories * factor, 1);
                parsed.Macros.Carbs    = Math.Round(parsed.Macros.Carbs    * factor, 1);
                parsed.Macros.Proteins = Math.Round(parsed.Macros.Proteins * factor, 1);
                parsed.Macros.Fats     = Math.Round(parsed.Macros.Fats     * factor, 1);
            }
            return parsed;
        }

        if (!MockAllowed) throw new ServiceUnavailableException("error.aiServiceUnavailable");
        return new NutritionOcrResponse
        {
            Name = "Produto",
            Unit = "g",
            Macros = new NutritionOcrMacros { Calories = 0, Carbs = 0, Proteins = 0, Fats = 0 }
        };
    }

    public async Task<HomeSync.Api.Models.MealPlan> GenerateWeeklyMealPlanAsync(List<HomeSync.Api.Models.Recipe> availableRecipes, List<HomeSync.Api.Models.PantryItem> pantryItems, DateTime weekStart, CancellationToken cancellationToken = default)
    {
        var plan = new HomeSync.Api.Models.MealPlan
        {
            WeekStartDate = weekStart,
            ProfileId = _userContext.ActiveProfileId,
            CreatedAt = DateTime.UtcNow,
            Entries = new List<HomeSync.Api.Models.MealPlanEntry>()
        };

        if (availableRecipes == null || availableRecipes.Count == 0)
        {
            return plan;
        }

        // Simplifica lista de receitas e despensa para economizar tokens
        var recipeListForPrompt = availableRecipes.Select(r => new
        {
            id = r.Id,
            title = r.Title,
            category = r.Category,
            ingredients = r.Ingredients.Select(i => i.Name).ToList()
        }).ToList();

        var pantryListForPrompt = pantryItems.Select(p => new
        {
            name = p.Name,
            quantity = p.Quantity,
            unit = p.Unit
        }).ToList();

        var prompt = "Você é um nutricionista e planejador de refeições inteligente integrado no aplicativo Chef Minimalista. " +
                     "Seu objetivo é planejar um cardápio semanal saudável de refeições utilizando as receitas fornecidas pelo usuário.\n\n" +
                     "Tente priorizar e casar as receitas cujos ingredientes principais estão disponíveis na despensa.\n\n" +
                     "Receitas Disponíveis:\n" + JsonSerializer.Serialize(recipeListForPrompt) + "\n\n" +
                     "Itens na Despensa:\n" + JsonSerializer.Serialize(pantryListForPrompt) + "\n\n" +
                     "Gere pelo menos 1 a 3 refeições por dia de forma lógica (ex: almoço e jantar todos os dias).";

        var responseSchema = new
        {
            type = "OBJECT",
            properties = new
            {
                entries = new
                {
                    type = "ARRAY",
                    items = new
                    {
                        type = "OBJECT",
                        properties = new
                        {
                            dayOfWeek = new { type = "INTEGER" },
                            mealType = new { type = "STRING" },
                            recipeId = new { type = "STRING" },
                            recipeTitle = new { type = "STRING" },
                            servings = new { type = "INTEGER" }
                        },
                        required = new[] { "dayOfWeek", "mealType", "recipeId", "recipeTitle", "servings" }
                    }
                }
            },
            required = new[] { "entries" }
        };

        string? text = null;
        try
        {
            text = await CallGeminiJsonAsync(new object[] { new { text = prompt } }, responseSchema, nameof(GenerateWeeklyMealPlanAsync), cancellationToken);
        }
        catch (ServiceUnavailableException)
        {
            // Diferente dos OCRs, o fallback aqui NÃO fabrica dados: distribui as receitas REAIS
            // do usuário em um plano básico — degradação legítima mesmo em produção (R19-A3).
        }

        if (!string.IsNullOrEmpty(text))
        {
            try
            {
                using var parsedDoc = JsonDocument.Parse(text);
                if (parsedDoc.RootElement.TryGetProperty("entries", out var entriesElement) && entriesElement.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in entriesElement.EnumerateArray())
                    {
                        plan.Entries.Add(new HomeSync.Api.Models.MealPlanEntry
                        {
                            DayOfWeek = item.GetProperty("dayOfWeek").GetInt32(),
                            MealType = item.GetProperty("mealType").GetString() ?? "Almoço",
                            RecipeId = item.GetProperty("recipeId").GetString() ?? "",
                            RecipeTitle = item.GetProperty("recipeTitle").GetString() ?? "",
                            Servings = item.TryGetProperty("servings", out var servEl) ? servEl.GetInt32() : 2
                        });
                    }
                }
            }
            catch (JsonException ex)
            {
                _logger.LogError(ex, "Resposta do Gemini não é o JSON esperado (GenerateWeeklyMealPlanAsync).");
            }
        }

        // Fallback: plano básico distribuindo as receitas existentes do próprio usuário.
        if (plan.Entries.Count == 0 && availableRecipes.Count > 0)
        {
            int recipeIdx = 0;
            string[] mealTypes = { "Almoço", "Jantar" };
            for (int day = 0; day <= 6; day++)
            {
                foreach (var meal in mealTypes)
                {
                    var recipe = availableRecipes[recipeIdx % availableRecipes.Count];
                    plan.Entries.Add(new HomeSync.Api.Models.MealPlanEntry
                    {
                        DayOfWeek = day,
                        MealType = meal,
                        RecipeId = recipe.Id ?? "",
                        RecipeTitle = recipe.Title,
                        Servings = 2
                    });
                    recipeIdx++;
                }
            }
        }

        return plan;
    }

    // --- Mocks de desenvolvimento (nunca servidos em produção — R19-A3) ---

    private static List<NfceItem> MockReceiptItems() => new()
    {
        new NfceItem { Name = "Acai Tropical Mix Balde 2kg", Quantity = 1.0, Unit = "un", Price = 49.99m, Tags = new() { "sobremesas", "doces" } },
        new NfceItem { Name = "Alface Hidroponica Folha D'agua", Quantity = 1.0, Unit = "un", Price = 5.49m, Tags = new() { "hortifruti", "verduras" } },
        new NfceItem { Name = "Biscoito Chimanguinho Coalhada", Quantity = 1.0, Unit = "un", Price = 4.99m, Tags = new() { "lanches", "biscoitos" } },
        new NfceItem { Name = "Tomate Promocao", Quantity = 1.931, Unit = "kg", Price = 6.99m, Tags = new() { "hortifruti", "legumes" } },
        new NfceItem { Name = "Chuchu Promocao", Quantity = 1.545, Unit = "kg", Price = 0.99m, Tags = new() { "hortifruti", "legumes" } },
        new NfceItem { Name = "Cebola Miuda Pct", Quantity = 1.0, Unit = "un", Price = 7.99m, Tags = new() { "hortifruti", "legumes" } },
        new NfceItem { Name = "Melancia Extra", Quantity = 3.915, Unit = "kg", Price = 3.99m, Tags = new() { "hortifruti", "frutas" } },
        new NfceItem { Name = "Goiaba Vermelha Extra", Quantity = 0.330, Unit = "kg", Price = 24.06m, Tags = new() { "hortifruti", "frutas" } },
        new NfceItem { Name = "Melao Promocao", Quantity = 1.458, Unit = "kg", Price = 7.99m, Tags = new() { "hortifruti", "frutas" } },
        new NfceItem { Name = "Banana Nanica", Quantity = 1.085, Unit = "kg", Price = 5.99m, Tags = new() { "hortifruti", "frutas" } },
        new NfceItem { Name = "Batata Yacon Bdja", Quantity = 0.665, Unit = "kg", Price = 13.00m, Tags = new() { "hortifruti", "legumes" } },
        new NfceItem { Name = "Abacate Extra", Quantity = 1.945, Unit = "kg", Price = 5.99m, Tags = new() { "hortifruti", "frutas" } },
    };

    private static PantryOcrResponse MockProductOcr() => new()
    {
        Name = "Açai Tropical Mix",
        Barcode = "7891234567890",
        Unit = "g",
        MatchPatterns = new List<string> { "acai tropical", "mix balde 2kg", "acai tropical mix" },
        Macros = new OcrMacros
        {
            Calories = 120,
            Carbs = 25,
            Protein = 1.5,
            Fat = 2.0
        }
    };
}
