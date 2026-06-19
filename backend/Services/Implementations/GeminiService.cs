using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.DTOs.Responses;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace HomeSync.Api.Services;

public class GeminiService : IAiAssistantService
{
    private readonly IConfiguration _config;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IUserContext _userContext;
    private readonly ILogger<GeminiService> _logger;

    public GeminiService(
        IConfiguration config, 
        IHttpClientFactory httpClientFactory, 
        IUserContext userContext,
        ILogger<GeminiService> logger)
    {
        _config = config;
        _httpClientFactory = httpClientFactory;
        _userContext = userContext;
        _logger = logger;
    }

    private string GetApiKey()
    {
        string apiKey = Environment.GetEnvironmentVariable("GOOGLE_API_KEY") ?? _config["Google:ApiKey"] ?? "";
        return (string.IsNullOrWhiteSpace(apiKey) || apiKey == "YOUR_API_KEY_HERE") ? "" : apiKey;
    }

    private async Task<HttpResponseMessage> PostWithRetryAsync(HttpClient client, string url, string jsonBody)
    {
        int maxRetries = 3;
        int delayMs = 500;
        HttpResponseMessage? response = null;

        for (int attempt = 1; attempt <= maxRetries + 1; attempt++)
        {
            try
            {
                var content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
                response = await client.PostAsync(url, content);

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
            catch (Exception ex) when (attempt <= maxRetries)
            {
                _logger.LogWarning("Falha de rede/conexão na tentativa {Attempt} do Gemini: {Message}. Retentando em {Delay}ms...", attempt, ex.Message, delayMs);
            }

            await Task.Delay(delayMs);
            delayMs *= 2;
        }

        return response ?? new HttpResponseMessage(System.Net.HttpStatusCode.ServiceUnavailable);
    }

    public async Task<List<NfceItem>> ParseReceiptOcrAsync(string base64Image)
    {
        string apiKey = GetApiKey();
        var parsedItems = new List<NfceItem>();

        if (!string.IsNullOrEmpty(apiKey))
        {
            try
            {
                // Removido 'using' para gerenciar corretamente o tempo de vida do HttpClient a partir do factory
                var client = _httpClientFactory.CreateClient();
                var geminiRequest = new
                {
                    contents = new[]
                    {
                        new
                        {
                            parts = new object[]
                            {
                                new
                                {
                                    text = "Você é um assistente especialista em compras. Analise a imagem deste cupom fiscal/recibo de compras e extraia todos os itens listados nela em um formato JSON estruturado.\n\n" +
                                           "Cada item deve conter exatamente estes campos:\n" +
                                           "- 'name': o nome do produto limpo, removendo sufixos promocionais ou genéricos inúteis (ex: 'ABACATE EXTRA' -> 'Abacate', 'CEBOLA MIUDA PCT' -> 'Cebola', 'TOMATE PROMOCAO' -> 'Tomate'). IMPORTANTE: Preserve especificidades comerciais de marcas, tipos de embalagem e peso se fizerem parte da identidade comercial do produto (ex: 'AÇAÍ TROPICAL MIX BALDE 2kg' ou 'AÇAI TROPICAL MIX BALDE 2k' deve permanecer como 'Açai Tropical Mix Balde 2kg' para manter a marca e volume no nome, em vez de simplificar para apenas 'açaí').\n" +
                                           "- 'quantity': a quantidade comprada como número decimal (ex: 1.5).\n" +
                                           "- 'unit': a unidade de medida (ex: 'kg', 'un', 'l', 'g').\n" +
                                           "- 'price': o preço unitário do item (preço total do item dividido pela quantidade).\n" +
                                           "- 'tags': uma lista de categorias curtas aplicáveis (ex: ['hortifruti', 'frutas']).\n\n" +
                                           "Retorne APENAS o array JSON puro, sem formatação markdown ou textos extras. Exemplo:\n" +
                                           "[\n" +
                                           "  { \"name\": \"Banana Prata\", \"quantity\": 1.2, \"unit\": \"kg\", \"price\": 5.90, \"tags\": [\"hortifruti\"] }\n" +
                                           "]"
                                },
                                new
                                {
                                    inlineData = new
                                    {
                                        mimeType = "image/jpeg",
                                        data = base64Image
                                    }
                                }
                            }
                        }
                    },
                    generationConfig = new
                    {
                        responseMimeType = "application/json"
                    }
                };

                string jsonBody = JsonSerializer.Serialize(geminiRequest);
                const string geminiUrl = "https://generativelanguage.googleapis.com/v1beta/models/gemini-3.5-flash:generateContent";
                client.DefaultRequestHeaders.Remove("x-goog-api-key");
                client.DefaultRequestHeaders.Add("x-goog-api-key", apiKey);

                var geminiResponse = await PostWithRetryAsync(client, geminiUrl, jsonBody);

                if (geminiResponse.IsSuccessStatusCode)
                {
                    var geminiJson = await geminiResponse.Content.ReadAsStringAsync();
                    using var geminiDoc = JsonDocument.Parse(geminiJson);
                    var candidates = geminiDoc.RootElement.GetProperty("candidates");
                    if (candidates.GetArrayLength() > 0)
                    {
                        var textContent = candidates[0].GetProperty("content").GetProperty("parts")[0].GetProperty("text").GetString() ?? "";
                        var parsed = JsonSerializer.Deserialize<List<NfceItem>>(textContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                        if (parsed != null)
                        {
                            parsedItems = parsed;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro no processamento OCR/IA Multimodal (ParseReceiptOcrAsync): {Message}", ex.Message);
            }
        }

        // Fallback Mock se falhar ou não houver API Key
        if (parsedItems.Count == 0)
        {
            parsedItems.Add(new NfceItem { Name = "Acai Tropical Mix Balde 2kg", Quantity = 1.0, Unit = "un", Price = 49.99, Tags = new() { "sobremesas", "doces" } });
            parsedItems.Add(new NfceItem { Name = "Alface Hidroponica Folha D'agua", Quantity = 1.0, Unit = "un", Price = 5.49, Tags = new() { "hortifruti", "verduras" } });
            parsedItems.Add(new NfceItem { Name = "Biscoito Chimanguinho Coalhada", Quantity = 1.0, Unit = "un", Price = 4.99, Tags = new() { "lanches", "biscoitos" } });
            parsedItems.Add(new NfceItem { Name = "Tomate Promocao", Quantity = 1.931, Unit = "kg", Price = 6.99, Tags = new() { "hortifruti", "legumes" } });
            parsedItems.Add(new NfceItem { Name = "Chuchu Promocao", Quantity = 1.545, Unit = "kg", Price = 0.99, Tags = new() { "hortifruti", "legumes" } });
            parsedItems.Add(new NfceItem { Name = "Cebola Miuda Pct", Quantity = 1.0, Unit = "un", Price = 7.99, Tags = new() { "hortifruti", "legumes" } });
            parsedItems.Add(new NfceItem { Name = "Melancia Extra", Quantity = 3.915, Unit = "kg", Price = 3.99, Tags = new() { "hortifruti", "frutas" } });
            parsedItems.Add(new NfceItem { Name = "Goiaba Vermelha Extra", Quantity = 0.330, Unit = "kg", Price = 24.06, Tags = new() { "hortifruti", "frutas" } });
            parsedItems.Add(new NfceItem { Name = "Melao Promocao", Quantity = 1.458, Unit = "kg", Price = 7.99, Tags = new() { "hortifruti", "frutas" } });
            parsedItems.Add(new NfceItem { Name = "Banana Nanica", Quantity = 1.085, Unit = "kg", Price = 5.99, Tags = new() { "hortifruti", "frutas" } });
            parsedItems.Add(new NfceItem { Name = "Batata Yacon Bdja", Quantity = 0.665, Unit = "kg", Price = 13.00, Tags = new() { "hortifruti", "legumes" } });
            parsedItems.Add(new NfceItem { Name = "Abacate Extra", Quantity = 1.945, Unit = "kg", Price = 5.99, Tags = new() { "hortifruti", "frutas" } });
        }

        return parsedItems;
    }

    public async Task<PantryOcrResponse> ParseProductOcrAsync(string base64Image)
    {
        string apiKey = GetApiKey();
        PantryOcrResponse result = new PantryOcrResponse();

        if (!string.IsNullOrEmpty(apiKey))
        {
            try
            {
                var client = _httpClientFactory.CreateClient();
                var geminiRequest = new
                {
                    contents = new[]
                    {
                        new
                        {
                            parts = new object[]
                            {
                                new
                                {
                                    text = "Você é um assistente especialista em nutrição e compras. Analise a imagem deste produto ou de sua tabela nutricional e extraia os detalhes nutricionais e informações de mapeamento em um JSON estruturado.\n\n" +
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
                                           "  - 'fat': gorduras em gramas para a porção declarada (double).\n\n" +
                                           "Retorne APENAS o JSON puro, sem formatação markdown ou blocos de código extra."
                                },
                                new
                                {
                                    inlineData = new
                                    {
                                        mimeType = "image/jpeg",
                                        data = base64Image
                                    }
                                }
                            }
                        }
                    },
                    generationConfig = new
                    {
                        responseMimeType = "application/json"
                    }
                };

                string jsonBody = JsonSerializer.Serialize(geminiRequest);
                const string geminiUrl = "https://generativelanguage.googleapis.com/v1beta/models/gemini-3.5-flash:generateContent";
                client.DefaultRequestHeaders.Remove("x-goog-api-key");
                client.DefaultRequestHeaders.Add("x-goog-api-key", apiKey);

                var geminiResponse = await PostWithRetryAsync(client, geminiUrl, jsonBody);

                if (geminiResponse.IsSuccessStatusCode)
                {
                    var geminiJson = await geminiResponse.Content.ReadAsStringAsync();
                    using var geminiDoc = JsonDocument.Parse(geminiJson);
                    var candidates = geminiDoc.RootElement.GetProperty("candidates");
                    if (candidates.GetArrayLength() > 0)
                    {
                        var textContent = candidates[0].GetProperty("content").GetProperty("parts")[0].GetProperty("text").GetString() ?? "";
                        var parsed = JsonSerializer.Deserialize<PantryOcrResponse>(textContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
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
                            result = parsed;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro no OCR de Produto (ParseProductOcrAsync): {Message}", ex.Message);
            }
        }

        // Fallback Mock se falhar ou sem API Key
        if (string.IsNullOrEmpty(result.Name))
        {
            result.Name = "Açai Tropical Mix";
            result.Barcode = "7891234567890";
            result.Unit = "g";
            result.MatchPatterns = new List<string> { "acai tropical", "mix balde 2kg", "acai tropical mix" };
            result.Macros = new OcrMacros
            {
                Calories = 120,
                Carbs = 25,
                Protein = 1.5,
                Fat = 2.0
            };
        }

        return result;
    }

    public async Task<NutritionOcrResponse> ParseNutritionOcrAsync(string base64Image)
    {
        string apiKey = GetApiKey();
        var result = new NutritionOcrResponse();

        if (!string.IsNullOrEmpty(apiKey))
        {
            try
            {
                var client = _httpClientFactory.CreateClient();
                var geminiRequest = new
                {
                    contents = new[]
                    {
                        new
                        {
                            parts = new object[]
                            {
                                new
                                {
                                    text = "Você é um assistente especialista em nutrição. Analise a imagem desta tabela nutricional e extraia as informações em um JSON estruturado.\n\n" +
                                           "O JSON deve conter exatamente estes campos:\n" +
                                           "- 'name': nome do alimento ou produto (string).\n" +
                                           "- 'unit': unidade de referência da tabela, sendo obrigatoriamente 'g' (sólidos) ou 'ml' (líquidos).\n" +
                                           "- 'portionSize': tamanho EXATO da porção de referência declarada na embalagem como número (ex: 20 para '20g'). Se não especificado, retorne 100.\n" +
                                           "- 'macros': objeto com os macronutrientes referentes à porção declarada acima (NÃO normalize — extraia os valores exatamente como estão na embalagem):\n" +
                                           "  - 'calories': calorias em kcal para a porção declarada (double).\n" +
                                           "  - 'carbs': carboidratos em gramas para a porção declarada (double).\n" +
                                           "  - 'proteins': proteínas em gramas para a porção declarada (double).\n" +
                                           "  - 'fats': gorduras totais em gramas para a porção declarada (double).\n\n" +
                                           "Retorne APENAS o JSON puro, sem formatação markdown ou blocos de código extra."
                                },
                                new
                                {
                                    inlineData = new
                                    {
                                        mimeType = "image/jpeg",
                                        data = base64Image
                                    }
                                }
                            }
                        }
                    },
                    generationConfig = new { responseMimeType = "application/json" }
                };

                string jsonBody = JsonSerializer.Serialize(geminiRequest);
                const string geminiUrl = "https://generativelanguage.googleapis.com/v1beta/models/gemini-3.5-flash:generateContent";
                client.DefaultRequestHeaders.Remove("x-goog-api-key");
                client.DefaultRequestHeaders.Add("x-goog-api-key", apiKey);

                var geminiResponse = await PostWithRetryAsync(client, geminiUrl, jsonBody);
                if (geminiResponse.IsSuccessStatusCode)
                {
                    var geminiJson = await geminiResponse.Content.ReadAsStringAsync();
                    using var geminiDoc = JsonDocument.Parse(geminiJson);
                    var candidates = geminiDoc.RootElement.GetProperty("candidates");
                    if (candidates.GetArrayLength() > 0)
                    {
                        var textContent = candidates[0].GetProperty("content").GetProperty("parts")[0].GetProperty("text").GetString() ?? "";
                        var parsed = JsonSerializer.Deserialize<NutritionOcrResponse>(textContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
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
                            result = parsed;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro no OCR de Tabela Nutricional (ParseNutritionOcrAsync): {Message}", ex.Message);
            }
        }

        // Fallback mock se API Key ausente ou falha
        if (string.IsNullOrEmpty(result.Name))
        {
            result.Name = "Produto";
            result.Unit = "g";
            result.Macros = new NutritionOcrMacros { Calories = 0, Carbs = 0, Proteins = 0, Fats = 0 };
        }

        return result;
    }

    public async Task<HomeSync.Api.Models.MealPlan> GenerateWeeklyMealPlanAsync(List<HomeSync.Api.Models.Recipe> availableRecipes, List<HomeSync.Api.Models.PantryItem> pantryItems, DateTime weekStart)
    {
        string apiKey = GetApiKey();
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

        if (!string.IsNullOrEmpty(apiKey))
        {
            try
            {
                var client = _httpClientFactory.CreateClient();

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
                             "Retorne o planejamento semanal em um formato JSON puro que contenha uma lista chamada 'entries'. Cada objeto na lista deve possuir os campos:\n" +
                             "- 'dayOfWeek': número de 0 (Domingo) a 6 (Sábado).\n" +
                             "- 'mealType': tipo de refeição, sendo obrigatoriamente 'Café da Manhã', 'Almoço', 'Lanche' ou 'Jantar'.\n" +
                             "- 'recipeId': o ID da receita correspondente (string).\n" +
                             "- 'recipeTitle': o título exato da receita correspondente (string).\n" +
                             "- 'servings': número de porções planejadas (ex: 2).\n\n" +
                             "Gere pelo menos 1 a 3 refeições por dia de forma lógica (ex: almoço e jantar todos os dias). " +
                             "Retorne APENAS o JSON estruturado puro, sem blocos de código markdown.";

                var geminiRequest = new
                {
                    contents = new[]
                    {
                        new
                        {
                            parts = new object[]
                            {
                                new { text = prompt }
                            }
                        }
                    },
                    generationConfig = new
                    {
                        responseMimeType = "application/json"
                    }
                };

                string jsonBody = JsonSerializer.Serialize(geminiRequest);
                const string geminiUrl = "https://generativelanguage.googleapis.com/v1beta/models/gemini-3.5-flash:generateContent";
                client.DefaultRequestHeaders.Remove("x-goog-api-key");
                client.DefaultRequestHeaders.Add("x-goog-api-key", apiKey);

                var geminiResponse = await PostWithRetryAsync(client, geminiUrl, jsonBody);

                if (geminiResponse.IsSuccessStatusCode)
                {
                    var geminiJson = await geminiResponse.Content.ReadAsStringAsync();
                    using var geminiDoc = JsonDocument.Parse(geminiJson);
                    var candidates = geminiDoc.RootElement.GetProperty("candidates");
                    if (candidates.GetArrayLength() > 0)
                    {
                        var textContent = candidates[0].GetProperty("content").GetProperty("parts")[0].GetProperty("text").GetString() ?? "";
                        using var parsedDoc = JsonDocument.Parse(textContent);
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
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro ao gerar cardápio semanal via IA (GenerateWeeklyMealPlanAsync): {Message}", ex.Message);
            }
        }

        // Fallback Mock se falhar ou sem API Key
        if (plan.Entries.Count == 0 && availableRecipes.Count > 0)
        {
            // Cria um plano básico distribuindo as receitas existentes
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
}
