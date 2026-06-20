using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;
using HomeSync.Api.Models;
using HomeSync.Api.Models.Nutrition;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services.NutritionProviders;

namespace HomeSync.Api.Tests.Services.Implementations.NutritionProviders
{
    public class GenericFallbackProviderTests
    {
        private readonly DbContextOptions<AppDbContext> _options;
        private readonly Mock<IDbContextFactory<AppDbContext>> _dbContextFactoryMock;
        private readonly Mock<ILogger<GenericFallbackProvider>> _loggerMock;
        private readonly GenericFallbackProvider _provider;

        public GenericFallbackProviderTests()
        {
            _options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .Options;

            _loggerMock = new Mock<ILogger<GenericFallbackProvider>>();
            _provider = new GenericFallbackProvider(new AppDbContext(_options));
        }

        [Fact]
        public async Task TryGetNutritionAsync_MatchByWord_SkipsShortWords()
        {
            using (var context = new AppDbContext(_options))
            {
                context.BaseIngredients.Add(new BaseIngredient { Id = 1, Name = "Ovo Cozido", Calories = 150 });
                await context.SaveChangesAsync();
            }

            var result = await _provider.TryGetNutritionAsync(null, "Um Ovo Frito", CancellationToken.None);

            Assert.NotNull(result);
            Assert.Contains("Ovo Cozido (Estimativa Genérica)", result.Name);
            Assert.Equal(150, result.Calories);
            Assert.True(result.IsGeneric);
            Assert.Equal(NutritionSources.GenericFallback, result.Source);
        }

        [Fact]
        public async Task TryGetNutritionAsync_FallbackZeroed_WhenNoMatch()
        {
            var result = await _provider.TryGetNutritionAsync("123", "Produto Inexistente", CancellationToken.None);

            Assert.NotNull(result);
            Assert.Equal("Produto Inexistente", result.Name);
            Assert.Equal(0, result.Calories);
            Assert.True(result.IsGeneric);
            Assert.Equal(NutritionSources.GenericFallback, result.Source);
            Assert.Equal("123", result.Barcode);
        }

        [Fact]
        public async Task TryGetNutritionAsync_NullName_ReturnsUnknownProduct()
        {
            var result = await _provider.TryGetNutritionAsync(null, null, CancellationToken.None);

            Assert.NotNull(result);
            Assert.Equal("Produto Desconhecido", result.Name);
            Assert.Equal(0, result.Calories);
            Assert.True(result.IsGeneric);
        }
    }
}
