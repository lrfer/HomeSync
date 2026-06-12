using HomeSync.Api.Models;
using MongoDB.Driver;

namespace HomeSync.Api.Repositories;

public class DietLogRepository : MongoRepository<DietLog>, IDietLogRepository
{
    public DietLogRepository(IMongoDatabase database) : base(database)
    {
    }
}
