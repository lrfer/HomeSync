using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using Moq;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Models;
using HomeSync.Api.Models.Nutrition;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using HomeSync.Api.Services.NutritionProviders;
using Microsoft.EntityFrameworkCore;

namespace HomeSync.Api.Tests.Services.Implementations
{
    public class MacronutrientEngineTests
    {
        private Mock<IDbContextFactory<AppDbContext>> _dbContextFactoryMock;
        private Mock<Microsoft.Extensions.Logging.ILogger<MacronutrientEngine>> _loggerMock;

        public MacronutrientEngineTests()
        {
            _dbContextFactoryMock = new Mock<IDbContextFactory<AppDbContext>>();
            _loggerMock = new Mock<Microsoft.Extensions.Logging.ILogger<MacronutrientEngine>>();
        }

        [Fact]
        public async Task LookupNutritionAsync_ShouldCallProvidersInOrder()
        {
            var barcode = "123456789";
            
            var provider1 = new Mock<INutritionProvider>();
            provider1.Setup(p => p.Order).Returns(10);
            provider1.Setup(p => p.TryGetNutritionAsync(barcode, null, It.IsAny<CancellationToken>()))
                     .ReturnsAsync((ProductNutritionDto?)null);

            var provider2 = new Mock<INutritionProvider>();
            provider2.Setup(p => p.Order).Returns(20);
            provider2.Setup(p => p.TryGetNutritionAsync(barcode, null, It.IsAny<CancellationToken>()))
                     .ReturnsAsync(new ProductNutritionDto { Barcode = barcode, Source = "Provider2" });

            var provider3 = new Mock<INutritionProvider>();
            provider3.Setup(p => p.Order).Returns(30);

            var engine = new MacronutrientEngine(
                new List<INutritionProvider> { provider3.Object, provider1.Object, provider2.Object },
                _dbContextFactoryMock.Object,
                _loggerMock.Object);

            var result = await engine.LookupNutritionAsync(barcode, null);

            Assert.NotNull(result);
            Assert.Equal("Provider2", result.Source);
            
            provider1.Verify(p => p.TryGetNutritionAsync(barcode, null, It.IsAny<CancellationToken>()), Times.Once);
            provider2.Verify(p => p.TryGetNutritionAsync(barcode, null, It.IsAny<CancellationToken>()), Times.Once);
            provider3.Verify(p => p.TryGetNutritionAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task LookupNutritionAsync_ShouldReturnFallbackIfAllProvidersFail()
        {
            var barcode = "123456789";
            
            var provider1 = new Mock<INutritionProvider>();
            provider1.Setup(p => p.Order).Returns(10);
            provider1.Setup(p => p.TryGetNutritionAsync(barcode, null, It.IsAny<CancellationToken>()))
                     .ReturnsAsync((ProductNutritionDto?)null);

            var engine = new MacronutrientEngine(
                new List<INutritionProvider> { provider1.Object },
                _dbContextFactoryMock.Object,
                _loggerMock.Object);

            var result = await engine.LookupNutritionAsync(barcode, null);

            Assert.NotNull(result);
            Assert.Equal(NutritionSources.GenericFallback, result.Source);
            Assert.True(result.IsGeneric);
            Assert.Equal(0, result.Calories);
        }

        // Novos casos de teste R11-QA para CrowdsourceProductAsync

        [Fact]
        public async Task CrowdsourceProductAsync_EmptyBarcode_ThrowsArgumentException()
        {
            var engine = new MacronutrientEngine(new List<INutritionProvider>(), _dbContextFactoryMock.Object, _loggerMock.Object);

            await Assert.ThrowsAsync<ArgumentException>(() => 
                engine.CrowdsourceProductAsync("", "Name", "Brand", new Macros(), "profile1"));
        }

        [Fact]
        public async Task CrowdsourceProductAsync_CreatesGlobalWhenNonExistent_AndCachesLocally()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .Options;

            _dbContextFactoryMock.Setup(f => f.CreateDbContextAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(() => new AppDbContext(options));

            var engine = new MacronutrientEngine(new List<INutritionProvider>(), _dbContextFactoryMock.Object, _loggerMock.Object);
            var barcode = "123456789";

            var result = await engine.CrowdsourceProductAsync(barcode, "Name", "Brand", new Macros { Calories = 100 }, "profile1");

            Assert.NotNull(result);
            Assert.Equal(barcode, result.Barcode);

            using var assertContext = new AppDbContext(options);
            var global = await assertContext.GlobalProducts.FirstOrDefaultAsync(g => g.Barcode == barcode);
            Assert.NotNull(global);
            Assert.Equal("profile1", global.CreatedByProfileId);
            Assert.Equal(100, global.MacrosPer100.Calories);

            var local = await assertContext.CommercialProducts.FirstOrDefaultAsync(c => c.Barcode == barcode);
            Assert.NotNull(local);
            Assert.Equal(100, local.Calories);
        }

        [Fact]
        public async Task CrowdsourceProductAsync_DoesNotRecreateGlobal_AndBlocksLocalOverwrite_WhenGlobalExists()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .Options;

            // Pre-seed global and local
            using (var preseedContext = new AppDbContext(options))
            {
                var barcode = "123456789";
                preseedContext.GlobalProducts.Add(new GlobalProduct { Id = "g1", Barcode = barcode, Name = "Old Global", CreatedByProfileId = "old_profile", MacrosPer100 = new Macros { Calories = 50 } });
                preseedContext.CommercialProducts.Add(new CommercialProduct { Id = 1, Barcode = barcode, Name = "Old Local", Calories = 50 });
                await preseedContext.SaveChangesAsync();
            }

            _dbContextFactoryMock.Setup(f => f.CreateDbContextAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(() => new AppDbContext(options));

            var engine = new MacronutrientEngine(new List<INutritionProvider>(), _dbContextFactoryMock.Object, _loggerMock.Object);

            var result = await engine.CrowdsourceProductAsync("123456789", "New Name", "New Brand", new Macros { Calories = 999 }, "new_profile");

            Assert.NotNull(result);

            using var assertContext = new AppDbContext(options);
            var global = await assertContext.GlobalProducts.FirstOrDefaultAsync(g => g.Barcode == "123456789");
            var local = await assertContext.CommercialProducts.FirstOrDefaultAsync(c => c.Barcode == "123456789");

            // Ensure no overwrite happened
            Assert.Equal("Old Global", global.Name);
            Assert.Equal("old_profile", global.CreatedByProfileId);
            Assert.Equal(50, global.MacrosPer100.Calories);

            Assert.Equal("Old Local", local.Name);
            Assert.Equal(50, local.Calories);
        }
    }
}
