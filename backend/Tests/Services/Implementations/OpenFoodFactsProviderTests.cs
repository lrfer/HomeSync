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

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
            
        var dbContextFactoryMock = new Mock<IDbContextFactory<AppDbContext>>();
        dbContextFactoryMock.Setup(f => f.CreateDbContextAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new AppDbContext(options));

        return new OpenFoodFactsProvider(
            _httpClientFactoryMock.Object,
            dbContextFactoryMock.Object,
            _loggerMock.Object);
    }

    [Fact]
    public async Task TryGetNutritionAsync_ValidProduct_ConvertsSodiumCorrectly()
    {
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
        }";
        var provider = CreateProvider(json);

        var result = await provider.TryGetNutritionAsync(barcode, null, CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal("Test Product", result.Name); // ToTitleCase applied
        Assert.Equal("Test Brand", result.Brand);
        Assert.Equal(250.5, result.Calories);
        Assert.Equal(30.2, result.Carbs);
        Assert.Equal(10.5, result.Proteins);
        Assert.Equal(5.0, result.Fats);
        Assert.Equal(2.0, result.Fiber);
        Assert.Equal(450.0, result.Sodium);
        Assert.Equal("OpenFoodFacts", result.Source);
    }

    [Fact]
    public async Task TryGetNutritionAsync_Status0_ReturnsNull()
    {
        var barcode = "123456789";
        var json = @"{ ""status"": 0 }";
        var provider = CreateProvider(json);

        var result = await provider.TryGetNutritionAsync(barcode, null, CancellationToken.None);

        Assert.Null(result);
    }

    [Fact]
    public async Task TryGetNutritionAsync_HttpError_ReturnsNull()
    {
        var barcode = "123456789";
        var provider = CreateProvider("", HttpStatusCode.InternalServerError);

        var result = await provider.TryGetNutritionAsync(barcode, null, CancellationToken.None);

        Assert.Null(result);
    }

    [Fact]
    public async Task TryGetNutritionAsync_InvalidBarcode_ReturnsNull()
    {
        var barcode = "invalid-barcode"; 
        var provider = CreateProvider("{ \"status\": 1 }");

        var result = await provider.TryGetNutritionAsync(barcode, null, CancellationToken.None);

        Assert.Null(result);
    }

    // Novos casos de teste R11-QA

    [Fact]
    public async Task TryGetNutritionAsync_NoProductProperty_ReturnsNull()
    {
        var barcode = "123456789";
        var json = @"{ ""status"": 1 }"; // status 1 mas sem objeto 'product'
        var provider = CreateProvider(json);

        var result = await provider.TryGetNutritionAsync(barcode, null, CancellationToken.None);

        Assert.Null(result);
    }

    [Fact]
    public async Task TryGetNutritionAsync_NoNutriments_ReturnsZeros()
    {
        var barcode = "123456789";
        var json = @"{
            ""status"": 1,
            ""product"": {
                ""product_name"": ""Test Product"",
                ""brands"": ""Test Brand""
            }
        }";
        var provider = CreateProvider(json);

        var result = await provider.TryGetNutritionAsync(barcode, null, CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal(0, result.Calories);
        Assert.Equal(0, result.Carbs);
        Assert.Equal(0, result.Proteins);
        Assert.Equal(0, result.Fats);
        Assert.Equal(0, result.Fiber);
        Assert.Equal(0, result.Sodium);
    }

    [Fact]
    public async Task TryGetNutritionAsync_NetworkException_ReturnsNull()
    {
        var barcode = "123456789";
        
        var handlerMock = new Mock<HttpMessageHandler>();
        handlerMock.Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("Timeout"));

        var client = new HttpClient(handlerMock.Object)
        {
            BaseAddress = new Uri("https://world.openfoodfacts.org/")
        };

        _httpClientFactoryMock.Setup(f => f.CreateClient("OpenFoodFacts")).Returns(client);

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
            
        var dbContextFactoryMock = new Mock<IDbContextFactory<AppDbContext>>();
        dbContextFactoryMock.Setup(f => f.CreateDbContextAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new AppDbContext(options));

        var provider = new OpenFoodFactsProvider(
            _httpClientFactoryMock.Object,
            dbContextFactoryMock.Object,
            _loggerMock.Object);

        var result = await provider.TryGetNutritionAsync(barcode, null, CancellationToken.None);

        Assert.Null(result);
    }

    [Fact]
    public async Task TryGetNutritionAsync_DbUpdateException_ReturnsDtoAnyway()
    {
        var barcode = "123456789";
        var json = @"{
            ""status"": 1,
            ""product"": {
                ""product_name"": ""Test Product""
            }
        }";

        var handlerMock = new Mock<HttpMessageHandler>();
        handlerMock.Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.OK,
                Content = new StringContent(json)
            });

        var client = new HttpClient(handlerMock.Object)
        {
            BaseAddress = new Uri("https://world.openfoodfacts.org/")
        };

        _httpClientFactoryMock.Setup(f => f.CreateClient("OpenFoodFacts")).Returns(client);

        var dbContextFactoryMock = new Mock<IDbContextFactory<AppDbContext>>();
        
        // Simular DbContext que falha ao salvar
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        var mockContext = new Mock<AppDbContext>(options);
        mockContext.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new DbUpdateException("Concurrency error"));

        // Mas o in-memory n funciona bem mockado partialmente. 
        // Vamos mockar CreateDbContextAsync para retornar um DbContext que lança exceção.
        // O DbSet precisa estar configurado, então a melhor forma é ter um AppDbContext real com inmemory, mas interceptar o SaveChangesAsync.
        // Já que AppDbContext não é interface e seus métodos DbSets não são virtuais, mockar SaveChangesAsync funciona se ele for virtual.
        // No DbContext do EF Core, SaveChangesAsync é virtual!
        
        var mockContext2 = new Mock<AppDbContext>(options) { CallBase = true };
        mockContext2.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new DbUpdateException("Cache concurrency error"));
            
        dbContextFactoryMock.Setup(f => f.CreateDbContextAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(mockContext2.Object);

        var provider = new OpenFoodFactsProvider(
            _httpClientFactoryMock.Object,
            dbContextFactoryMock.Object,
            _loggerMock.Object);

        var result = await provider.TryGetNutritionAsync(barcode, null, CancellationToken.None);

        // Deve ignorar a DbUpdateException de cache e retornar o DTO extraído
        Assert.NotNull(result);
        Assert.Equal("Test Product", result.Name);
    }
}
