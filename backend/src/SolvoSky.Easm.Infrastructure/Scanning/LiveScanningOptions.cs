using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

using SolvoSky.Easm.Application.Settings;
using SolvoSky.Easm.Infrastructure.Persistence;

namespace SolvoSky.Easm.Infrastructure.Scanning;

/// <summary>
/// The Worker's scanner settings: the server's configuration with the values saved in CPanel → Platform settings on
/// top. Every scanner reads it through <c>IOptions&lt;ScanningOptions&gt;</c>, so a saved change applies to the next
/// scan without a restart. A running scan keeps the values it started with where it read them once.
/// </summary>
public sealed class LiveScanningOptions : IOptions<ScanningOptions>
{
    private readonly ScanningOptions _server;
    private volatile ScanningOptions _current;

    public LiveScanningOptions(IOptionsFactory<ScanningOptions> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        _server = factory.Create(Microsoft.Extensions.Options.Options.DefaultName);
        _current = _server;
    }

    public ScanningOptions Value => _current;

    /// <summary>Always starts from the server's configuration, so a removed setting falls back to it.</summary>
    public void Apply(IReadOnlyDictionary<string, string> saved) => _current = _server.With(saved);
}

/// <summary>Reads the saved scanner settings. Called before each step that depends on them (claiming, scheduling, IP lookups).</summary>
public sealed class ScanningSettingsRefresher(EasmDbContext db, LiveScanningOptions options)
{
    private static readonly List<string> Keys = SettingDefinitions.Scanning.Select(d => d.Key).ToList();

    public async Task RefreshAsync(CancellationToken cancellationToken)
    {
        var rows = await db.PlatformSettings
            .AsNoTracking()
            .Where(s => Keys.Contains(s.Key))
            .Select(s => new { s.Key, s.Value })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        options.Apply(rows.ToDictionary(r => r.Key, r => r.Value, StringComparer.Ordinal));
    }
}