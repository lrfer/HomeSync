using HomeSync.Api.Models;
using HomeSync.Api.Repositories.Interfaces;

namespace HomeSync.Api.Repositories.Implementations;

public class DietLogRepository : SqlRepository<DietLog>, IDietLogRepository
{
    public DietLogRepository(AppDbContext context) : base(context)
    {
    }
}
