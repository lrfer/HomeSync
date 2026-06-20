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
    public class ThrowingAppDbContext : AppDbContext
    {
        public ThrowingAppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

        public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            throw new DbUpdateException("Simulated concurrency error");
        }
    }

    public class GlobalCatalogProviderTests
    {
        private readonly DbContextOptions<AppDbContext> _options;
        private readonly Mock<IDbContextFactory<AppDbContext>> _dbContextFactoryMock;
        private readonly Mock<ILogger<GlobalCatalogProvider>> _loggerMock;
        private readonly GlobalCatalogProvider _provider;

        private readonly Mock<IRepository<GlobalProduct>> _repoMock;

        public GlobalCatalogProviderTests()
        {
            _options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .Options;

            _dbContextFactoryMock = new Mock<IDbContextFactory<AppDbContext>>();
            _dbContextFactoryMock.Setup(f => f.CreateDbContextAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(() => new AppDbContext(_options));

            _repoMock = new Mock<IRepository<GlobalProduct>>();
            _loggerMock = new Mock<ILogger<GlobalCatalogProvider>>();
            _provider = new GlobalCatalogProvider(_repoMock.Object, _dbContextFactoryMock.Object, _loggerMock.Object);
        }

        [Fact]
        public async Task TryGetNutritionAsync_EmptyBarcode_ReturnsNull()
        {
            var result = await _provider.TryGetNutritionAsync("", "Name", CancellationToken.None);
            Assert.Null(result);
        }

        [Fact]
        public async Task TryGetNutritionAsync_Found_CachesLocally_AndReturnsDto()
        {
            var barcode = "123456789";
            var globalProduct = new GlobalProduct { Id = "g1", Barcode = barcode, Name = "Global Product", MacrosPer100 = new Macros { Calories = 100 } };
            
            _repoMock.Setup(r => r.FindOneAsync(It.IsAny<System.Linq.Expressions.Expression<System.Func<GlobalProduct, bool>>>()))
                .ReturnsAsync(globalProduct);

            var result = await _provider.TryGetNutritionAsync(barcode, null, CancellationToken.None);

            Assert.NotNull(result);
            Assert.Equal("Global Product", result.Name);
            Assert.Equal(NutritionSources.GlobalPostgres, result.Source);

            using (var assertContext = new AppDbContext(_options))
            {
                var cached = await assertContext.CommercialProducts.FirstOrDefaultAsync(c => c.Barcode == barcode);
                Assert.NotNull(cached);
                Assert.Equal("Global Product", cached.Name);
                Assert.Equal(100, cached.Calories);
            }
        }

        [Fact]
        public async Task TryGetNutritionAsync_DbUpdateException_DegradesGracefully_AndReturnsDto()
        {
            var barcode = "123456789";
            var globalProduct = new GlobalProduct { Id = "g2", Barcode = barcode, Name = "Global Exception", MacrosPer100 = new Macros { Calories = 50 } };
            
            _repoMock.Setup(r => r.FindOneAsync(It.IsAny<System.Linq.Expressions.Expression<System.Func<GlobalProduct, bool>>>()))
                .ReturnsAsync(globalProduct);

            // Return custom context that throws on SaveChanges
            _dbContextFactoryMock.Setup(f => f.CreateDbContextAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(() => new ThrowingAppDbContext(_options));

            var result = await _provider.TryGetNutritionAsync(barcode, null, CancellationToken.None);

            // Should still return DTO successfully despite DbUpdateException during cache insertion
            Assert.NotNull(result);
            Assert.Equal("Global Exception", result.Name);
            Assert.Equal(NutritionSources.GlobalPostgres, result.Source);
        }
    }
}
