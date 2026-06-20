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
        [Fact]
        public async Task LookupNutritionAsync_ShouldCallProvidersInOrder()
        {
            // Arrange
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

            var mockGlobalRepo = new Mock<IRepository<GlobalProduct>>();
            
            // Note: DbContext mocking for EF Core is complex without a real builder, 
            // but we can pass null for AppDbContext here if we only test the engine logic itself
            var mockLogger = new Mock<Microsoft.Extensions.Logging.ILogger<MacronutrientEngine>>();

            var engine = new MacronutrientEngine(
                new List<INutritionProvider> { provider3.Object, provider1.Object, provider2.Object },
                null!,
                mockGlobalRepo.Object,
                mockLogger.Object);

            // Act
            var result = await engine.LookupNutritionAsync(barcode, null);

            // Assert
            Assert.NotNull(result);
            Assert.Equal("Provider2", result.Source);
            
            provider1.Verify(p => p.TryGetNutritionAsync(barcode, null, It.IsAny<CancellationToken>()), Times.Once);
            provider2.Verify(p => p.TryGetNutritionAsync(barcode, null, It.IsAny<CancellationToken>()), Times.Once);
            // provider3 should not be called because provider2 returned a result
            provider3.Verify(p => p.TryGetNutritionAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task LookupNutritionAsync_ShouldReturnFallbackIfAllProvidersFail()
        {
            // Arrange
            var barcode = "123456789";
            
            var provider1 = new Mock<INutritionProvider>();
            provider1.Setup(p => p.Order).Returns(10);
            provider1.Setup(p => p.TryGetNutritionAsync(barcode, null, It.IsAny<CancellationToken>()))
                     .ReturnsAsync((ProductNutritionDto?)null);

            var mockGlobalRepo = new Mock<IRepository<GlobalProduct>>();
            
            var mockLogger = new Mock<Microsoft.Extensions.Logging.ILogger<MacronutrientEngine>>();

            var engine = new MacronutrientEngine(
                new List<INutritionProvider> { provider1.Object },
                null!,
                mockGlobalRepo.Object,
                mockLogger.Object);

            // Act
            var result = await engine.LookupNutritionAsync(barcode, null);

            // Assert
            Assert.NotNull(result);
            Assert.Equal("GenericFallback", result.Source);
            Assert.True(result.IsGeneric);
            Assert.Equal(0, result.Calories);
        }
    }
}
