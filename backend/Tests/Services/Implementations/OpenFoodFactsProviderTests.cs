using System;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using Moq;
using Moq.Protected;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using HomeSync.Api.Services.NutritionProviders;
using HomeSync.Api.Models;
using HomeSync.Api.Models.Nutrition;
using HomeSync.Api.Repositories;

namespace HomeSync.Api.Tests.Services.Implementations;

public class OpenFoodFactsProviderTests
{
    private readonly Mock<IHttpClientFactory> _httpClientFactoryMock = new();
    private readonly Mock<ILogger<OpenFoodFactsProvider>> _loggerMock = new();

    private OpenFoodFactsProvider CreateProvider(string jsonResponse, HttpStatusCode statusCode = HttpStatusCode.OK)
    {
        var handlerMock = new Mock<HttpMessageHandler>();
        handlerMock.Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage
            {
                StatusCode = statusCode,
                Content = new StringContent(jsonResponse)
            });

        var client = new HttpClient(handlerMock.Object)
        {
            BaseAddress = new Uri("https://world.openfoodfacts.org/")
        };

        _httpClientFactoryMock.Setup(f => f.CreateClient("OpenFoodFacts")).Returns(client);

        var options = new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        var dbContext = new AppDbContext(options);

        return new OpenFoodFactsProvider(
            _httpClientFactoryMock.Object,
            dbContext,
            _loggerMock.Object);
    }

    [Fact]
    public async Task TryGetNutritionAsync_ValidProduct_ConvertsSodiumCorrectly()
    {
        // Arrange
        var barcode = "123456789";
        var json = @"{
            ""status"": 1,
            ""product"": {
                ""product_name"": ""Test Product"",
                ""brands"": ""Test Brand"",
                ""nutriments"": {
                    ""energy-kcal_100g"": 250.5,
                    ""carbohydrates_100g"": 30.2,
                    ""proteins_100g"": 10.5,
                    ""fat_100g"": 5.0,
                    ""fiber_100g"": 2.0,
                    ""sodium_100g"": 0.45 
                }
            }
        }"; // 0.45g sodium = 450mg

        var provider = CreateProvider(json);

        // Act
        var result = await provider.TryGetNutritionAsync(barcode, null, CancellationToken.None);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("test product", result.Name); // The provider calls ToLowerInvariant()
        Assert.Equal("Test Brand", result.Brand);
        Assert.Equal(250.5, result.Calories);
        Assert.Equal(30.2, result.Carbs);
        Assert.Equal(10.5, result.Proteins);
        Assert.Equal(5.0, result.Fats);
        Assert.Equal(2.0, result.Fiber);
        Assert.Equal(450.0, result.Sodium); // converted from g to mg
        Assert.Equal("OpenFoodFacts", result.Source);
    }

    [Fact]
    public async Task TryGetNutritionAsync_Status0_ReturnsNull()
    {
        // Arrange
        var barcode = "123456789";
        var json = @"{ ""status"": 0 }";
        var provider = CreateProvider(json);

        // Act
        var result = await provider.TryGetNutritionAsync(barcode, null, CancellationToken.None);

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task TryGetNutritionAsync_HttpError_ReturnsNull()
    {
        // Arrange
        var barcode = "123456789";
        var provider = CreateProvider("", HttpStatusCode.InternalServerError);

        // Act
        var result = await provider.TryGetNutritionAsync(barcode, null, CancellationToken.None);

        // Assert
        Assert.Null(result);
    }
}
