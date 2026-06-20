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
    public class LocalCatalogProviderTests
    {
        private readonly DbContextOptions<AppDbContext> _options;
        private readonly Mock<IDbContextFactory<AppDbContext>> _dbContextFactoryMock;
        private readonly Mock<ILogger<LocalCatalogProvider>> _loggerMock;
        private readonly LocalCatalogProvider _provider;

        public LocalCatalogProviderTests()
        {
            _options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .Options;

            _loggerMock = new Mock<ILogger<LocalCatalogProvider>>();
            _provider = new LocalCatalogProvider(new AppDbContext(_options));
        }

        [Fact]
        public async Task TryGetNutritionAsync_PrecedenceBarcodeOverName()
        {
            var barcode = "123456789";
            var name = "Test Product";
            
            using (var context = new AppDbContext(_options))
            {
                context.CommercialProducts.Add(new CommercialProduct { Id = 1, Barcode = barcode, Name = "Product By Barcode", Calories = 100 });
                context.CommercialProducts.Add(new CommercialProduct { Id = 2, Barcode = "000000", Name = name, Calories = 50 });
                await context.SaveChangesAsync();
            }

            var result = await _provider.TryGetNutritionAsync(barcode, name, CancellationToken.None);

            Assert.NotNull(result);
            Assert.Equal("Product By Barcode", result.Name);
            Assert.Equal(100, result.Calories);
        }

        [Fact]
        public async Task TryGetNutritionAsync_ILikeByName()
        {
            using (var context = new AppDbContext(_options))
            {
                context.CommercialProducts.Add(new CommercialProduct { Id = 1, Barcode = "111", Name = "ARROZ INTEGRAL", Calories = 350 });
                await context.SaveChangesAsync();
            }

            var result = await _provider.TryGetNutritionAsync(null, "arroz integral", CancellationToken.None);

            Assert.NotNull(result);
            Assert.Equal("Arroz Integral", result.Name);
            Assert.Equal(350, result.Calories);
        }

        [Fact]
        public async Task TryGetNutritionAsync_FallbackToBaseIngredient()
        {
            using (var context = new AppDbContext(_options))
            {
                context.BaseIngredients.Add(new BaseIngredient { Id = 1, Name = "Feijao", Calories = 120 });
                await context.SaveChangesAsync();
            }

            var result = await _provider.TryGetNutritionAsync(null, "feijao", CancellationToken.None);

            Assert.NotNull(result);
            Assert.Equal("Feijao", result.Name);
            Assert.Equal(120, result.Calories);
            Assert.True(result.IsGeneric);
        }
    }
}
