using HomeSync.Api.Models;
using HomeSync.Api.Repositories.Sqlite;

namespace HomeSync.Api.Repositories;

public class DietLogRepository : SqlRepository<DietLog>, IDietLogRepository
{
    public DietLogRepository(AppDbContext context) : base(context)
    {
    }
}
