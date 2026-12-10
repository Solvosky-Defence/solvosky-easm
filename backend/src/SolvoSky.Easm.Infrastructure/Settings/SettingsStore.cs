using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

using SolvoSky.Easm.Application.Settings;
using SolvoSky.Easm.Domain.Catalog;
using SolvoSky.Easm.Infrastructure.Persistence;
using SolvoSky.Easm.Infrastructure.Scanning;

namespace SolvoSky.Easm.Infrastructure.Settings;

/// <summary>Write-side access for CPanel → Platform settings (platform-wide catalogue tables, no tenant data).</summary>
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
}

/// <summary>
/// Scanner values from this process's configuration (section <c>Scanning</c>). On Render the API and the Worker share
/// one container and one set of variables; when they run apart, give both the same <c>Scanning</c> values.
/// </summary>
internal sealed class ScanningServerDefaults(IOptions<ScanningOptions> options) : IScanningServerDefaults
{
    public IReadOnlyDictionary<string, string> Values { get; } = options.Value.ToSettings();
}