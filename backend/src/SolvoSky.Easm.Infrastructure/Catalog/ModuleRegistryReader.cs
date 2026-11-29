using System.Text.Json;

using Microsoft.EntityFrameworkCore;

using SolvoSky.Easm.Application.Catalog;
using SolvoSky.Easm.Domain.Catalog;
using SolvoSky.Easm.Infrastructure.Persistence;

namespace SolvoSky.Easm.Infrastructure.Catalog;

internal sealed class ModuleRegistryReader(EasmDbContext db) : IModuleRegistryReader
{
    public async Task<IReadOnlyList<ModuleDto>> GetVisibleModulesAsync(CancellationToken cancellationToken)
    {
        // Projection in SQL (no entity tracking); enum → string mapping happens in memory.
        var rows = await db.ModuleDefinitions
            .AsNoTracking()
            .Where(m => m.Status != CatalogStatus.Hidden)
            .OrderBy(m => m.DisplayOrder)
            .Select(m => new
            {
                m.Code,
                m.Name,
                m.Description,
                m.IconKey,
                m.RouteKey,
                m.Status,
                m.DisplayOrder,
                SubModules = m.SubModules
                    .Where(s => s.Status != CatalogStatus.Hidden)
                    .OrderBy(s => s.DisplayOrder)
                    .Select(s => new
                    {
                        s.Code,
                        s.Name,
                        s.RouteKey,
                        s.Status,
                        s.DisplayOrder,
                        Columns = s.Columns
                            .Where(c => c.IsVisible)
                            .OrderBy(c => c.DisplayOrder)
                            .Select(c => new { c.Key, c.Header, c.Kind, c.IsOptional, c.IsSortable })
                            .ToList(),
                    })
                    .ToList(),
            })
            .ToListAsync(cancellationToken);

        return rows
            .Select(m => new ModuleDto(
                m.Code,
                m.Name,
                m.Description,
                m.IconKey,
                m.RouteKey,
                m.Status.ToString(),
                m.DisplayOrder,
                m.SubModules.Select(s => new SubModuleDto(
                    s.Code,
                    s.Name,
                    s.RouteKey,
                    s.Status.ToString(),
                    s.DisplayOrder,
                    s.Columns.Select(c => new ColumnDto(
                        c.Key,
                        c.Header,
                        JsonNamingPolicy.CamelCase.ConvertName(c.Kind.ToString()),
                        c.IsOptional,
                        c.IsSortable)).ToList())).ToList()))
            .ToList();
    }
}