using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

using SolvoSky.Easm.Application.Settings;
using SolvoSky.Easm.Domain.Catalog;
using SolvoSky.Easm.Infrastructure.Persistence;
using SolvoSky.Easm.Infrastructure.Scanning;

namespace SolvoSky.Easm.Infrastructure.Settings;

/// <summary>Write-side access for CPanel → Platform settings (platform-wide catalogue tables; of tenant data only a count).</summary>
internal sealed class SettingsStore(EasmDbContext db) : ISettingsStore
{
    public async Task<IReadOnlyList<PlatformSetting>> GetSettingsAsync(IReadOnlyCollection<string> keys, CancellationToken cancellationToken)
    {
        var wanted = keys.ToList();
        return await db.PlatformSettings.Where(s => wanted.Contains(s.Key)).ToListAsync(cancellationToken);
    }

    public void Add(PlatformSetting setting) => db.PlatformSettings.Add(setting);

    public async Task<IReadOnlyList<ModuleDefinition>> GetModulesAsync(CancellationToken cancellationToken) =>
        await db.ModuleDefinitions
            .Include(m => m.SubModules)
            .OrderBy(m => m.DisplayOrder)
            .ToListAsync(cancellationToken);

    public Task<string?> GetUserNameAsync(Guid userId, CancellationToken cancellationToken) =>
        db.Users.Where(u => u.Id == userId).Select(u => (string?)u.DisplayName).FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<IdentifierTypeDefinition>> GetIdentifierTypesAsync(CancellationToken cancellationToken) =>
        await db.IdentifierTypes.OrderBy(t => t.DisplayOrder).ToListAsync(cancellationToken);

    /// <summary>Platform-level count across organisations (Super Admin only), so the tenant filter is off.</summary>
    public async Task<IReadOnlyDictionary<string, int>> CountIdentifiersByTypeAsync(CancellationToken cancellationToken) =>
        await db.Identifiers.IgnoreQueryFilters()
            .Where(i => !i.IsDeleted)
            .GroupBy(i => i.TypeCode)
            .Select(g => new { Type = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Type, g => g.Count, StringComparer.Ordinal, cancellationToken);
}

/// <summary>
/// Scanner values from this process's configuration (section <c>Scanning</c>). On Render the API and the Worker share
/// one container and one set of variables; when they run apart, give both the same <c>Scanning</c> values.
/// </summary>
internal sealed class ScanningServerDefaults(IOptions<ScanningOptions> options) : IScanningServerDefaults
{
    public IReadOnlyDictionary<string, string> Values { get; } = options.Value.ToSettings();
}