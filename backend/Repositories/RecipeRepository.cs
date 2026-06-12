using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories.Sqlite;

namespace HomeSync.Api.Repositories;

public class RecipeRepository : SqlRepository<Recipe>, IRecipeRepository
{
    private readonly AppDbContext _context;

    public RecipeRepository(AppDbContext context) : base(context)
    {
        _context = context;
    }

    public async Task<List<Recipe>> SearchByProfileAsync(string query, string? profileId)
    {
        var normalized = query.ToLower();
        var dbQuery = _context.Recipes.AsQueryable();

        if (!string.IsNullOrEmpty(profileId))
        {
            dbQuery = dbQuery.Where(r => r.ProfileId == profileId);
        }

        return await dbQuery
            .Where(r => r.Title.ToLower().Contains(normalized) || r.Description.ToLower().Contains(normalized))
            .ToListAsync();
    }

    public async Task<List<Recipe>> GetByCategoryAndProfileAsync(string category, string? profileId)
    {
        var dbQuery = _context.Recipes.Where(r => r.Category.ToLower() == category.ToLower());
        if (!string.IsNullOrEmpty(profileId))
        {
            dbQuery = dbQuery.Where(r => r.ProfileId == profileId);
        }
        return await dbQuery.ToListAsync();
    }

    public async Task<List<Recipe>> GetByTagsAndProfileAsync(List<string> tags, string? profileId)
    {
        var dbQuery = _context.Recipes.AsQueryable();
        if (!string.IsNullOrEmpty(profileId))
        {
            dbQuery = dbQuery.Where(r => r.ProfileId == profileId);
        }

        var allRecipes = await dbQuery.ToListAsync();
        return allRecipes
            .Where(r => r.Tags != null && r.Tags.Any(t => tags.Any(x => x.Equals(t, StringComparison.OrdinalIgnoreCase))))
            .ToList();
    }
}
