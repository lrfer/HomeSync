using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Repositories;
using Microsoft.EntityFrameworkCore;

namespace HomeSync.Api.Features.SystemLogs;

public class GetTableDataQueryHandler : IQueryHandler<GetTableDataQuery, (List<JsonElement> Items, long TotalItems, int TotalPages)>
{
    private readonly AppDbContext _context;

    public GetTableDataQueryHandler(AppDbContext context)
    {
        _context = context;
    }

    public async Task<(List<JsonElement> Items, long TotalItems, int TotalPages)> HandleAsync(GetTableDataQuery query, CancellationToken cancellationToken = default)
    {
        int safePageSize = Math.Clamp(query.PageSize, 1, 1000);
        int safePage = Math.Max(query.Page, 1);

        var validTables = _context.Model.GetEntityTypes()
            .Select(t => t.GetTableName())
            .Where(t => t != null)
            .Cast<string>()
            .ToList();

        if (!validTables.Contains(query.TableName))
        {
            throw new ArgumentException("Coleção/tabela inválida.");
        }

        var connection = _context.Database.GetDbConnection();
        var wasOpen = connection.State == System.Data.ConnectionState.Open;
        if (!wasOpen)
        {
            await connection.OpenAsync(cancellationToken);
        }

        try
        {
            long totalItems = 0;
            using (var countCmd = connection.CreateCommand())
            {
                countCmd.CommandText = $"SELECT COUNT(*) FROM \"{query.TableName}\"";
                var countResult = await countCmd.ExecuteScalarAsync(cancellationToken);
                totalItems = Convert.ToInt64(countResult);
            }

            var totalPages = (int)Math.Ceiling((double)totalItems / safePageSize);
            var itemsList = new List<JsonElement>();
            var rawRows = new List<Dictionary<string, object?>>();

            using (var dataCmd = connection.CreateCommand())
            {
                dataCmd.CommandText = $"SELECT * FROM \"{query.TableName}\" LIMIT @limit OFFSET @offset";
                
                var limitParam = dataCmd.CreateParameter();
                limitParam.ParameterName = "@limit";
                limitParam.Value = safePageSize;
                dataCmd.Parameters.Add(limitParam);

                var offsetParam = dataCmd.CreateParameter();
                offsetParam.ParameterName = "@offset";
                offsetParam.Value = (safePage - 1) * safePageSize;
                dataCmd.Parameters.Add(offsetParam);

                using (var reader = await dataCmd.ExecuteReaderAsync(cancellationToken))
                {
                    while (await reader.ReadAsync(cancellationToken))
                    {
                        var rowDict = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                        for (int i = 0; i < reader.FieldCount; i++)
                        {
                            var name = reader.GetName(i);
                            var val = reader.IsDBNull(i) ? null : reader.GetValue(i);
                            rowDict[name] = val;
                        }
                        rawRows.Add(rowDict);
                    }
                }
            }

            var familyIds = new HashSet<string>();
            var profileIds = new HashSet<string>();
            var userIds = new HashSet<string>();
            var baseIngredientIds = new HashSet<int>();

            foreach (var row in rawRows)
            {
                var fVal = SystemLogsHelpers.TryGetStringValue(row, "FamilyId", "family_id");
                if (fVal != null) familyIds.Add(fVal);

                var pVal = SystemLogsHelpers.TryGetStringValue(row, "ProfileId", "profile_id");
                if (pVal != null) profileIds.Add(pVal);

                var uVal = SystemLogsHelpers.TryGetStringValue(row, "UserId", "user_id");
                if (uVal != null) userIds.Add(uVal);

                var biVal = SystemLogsHelpers.TryGetStringValue(row, "BaseIngredientId", "base_ingredient_id");
                if (biVal != null && int.TryParse(biVal, out var biId))
                    baseIngredientIds.Add(biId);
            }

            var familyMap = new Dictionary<string, string>();
            if (familyIds.Count > 0)
            {
                var resolved = await _context.Families
                    .Where(f => familyIds.Contains(f.Id!))
                    .Select(f => new { f.Id, f.Name })
                    .ToListAsync(cancellationToken);
                foreach (var f in resolved)
                {
                    if (f.Id != null) familyMap[f.Id] = f.Name;
                }
            }

            var profileMap = new Dictionary<string, string>();
            if (profileIds.Count > 0)
            {
                var resolved = await _context.UserProfiles
                    .Where(p => profileIds.Contains(p.Id!))
                    .Select(p => new { p.Id, p.Name })
                    .ToListAsync(cancellationToken);
                foreach (var p in resolved)
                {
                    if (p.Id != null) profileMap[p.Id] = p.Name;
                }
            }

            var userMap = new Dictionary<string, string>();
            if (userIds.Count > 0)
            {
                var resolved = await _context.Users
                    .Where(u => userIds.Contains(u.Id!))
                    .Select(u => new { u.Id, u.Name })
                    .ToListAsync(cancellationToken);
                foreach (var u in resolved)
                {
                    if (u.Id != null) userMap[u.Id] = u.Name;
                }
            }

            var baseIngredientMap = new Dictionary<int, string>();
            if (baseIngredientIds.Count > 0)
            {
                var resolved = await _context.BaseIngredients
                    .Where(bi => baseIngredientIds.Contains(bi.Id))
                    .Select(bi => new { bi.Id, bi.Name })
                    .ToListAsync(cancellationToken);
                foreach (var bi in resolved)
                {
                    baseIngredientMap[bi.Id] = bi.Name;
                }
            }

            foreach (var row in rawRows)
            {
                var fId = SystemLogsHelpers.TryGetStringValue(row, "FamilyId", "family_id");
                if (fId != null)
                {
                    familyMap.TryGetValue(fId, out var fName);
                    row["Family"] = new { Id = fId, Name = fName ?? "Desconhecido" };
                }

                var pId = SystemLogsHelpers.TryGetStringValue(row, "ProfileId", "profile_id");
                if (pId != null)
                {
                    profileMap.TryGetValue(pId, out var pName);
                    row["Profile"] = new { Id = pId, Name = pName ?? "Desconhecido" };
                }

                var uId = SystemLogsHelpers.TryGetStringValue(row, "UserId", "user_id");
                if (uId != null)
                {
                    userMap.TryGetValue(uId, out var uName);
                    row["User"] = new { Id = uId, Name = uName ?? "Desconhecido" };
                }

                var biVal = SystemLogsHelpers.TryGetStringValue(row, "BaseIngredientId", "base_ingredient_id");
                if (biVal != null && int.TryParse(biVal, out var biId))
                {
                    baseIngredientMap.TryGetValue(biId, out var biName);
                    row["BaseIngredient"] = new { Id = biId, Name = biName ?? "Desconhecido" };
                }

                SystemLogsHelpers.MaskSensitiveFields(row);

                var json = JsonSerializer.Serialize(row);
                var elem = JsonSerializer.Deserialize<JsonElement>(json);
                itemsList.Add(elem);
            }

            return (itemsList, totalItems, totalPages);
        }
        finally
        {
            if (!wasOpen)
            {
                await connection.CloseAsync();
            }
        }
    }
}
