using System.Globalization;

using FluentValidation;

using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Identity;
using SolvoSky.Easm.Domain.Catalog;
using SolvoSky.Easm.Domain.Common;
using SolvoSky.Easm.Domain.Tenancy;

namespace SolvoSky.Easm.Application.Settings;

// General and Scanning tabs (SRS FR-ADM-SET-01/02).

public sealed class UpdateGeneralSettingsRequestValidator : AbstractValidator<UpdateGeneralSettingsRequest>
{
    public UpdateGeneralSettingsRequestValidator()
    {
        RuleFor(x => x.TrialDays).Must(SettingDefinitions.TrialDays.Allows).WithMessage(SettingDefinitions.TrialDays.RangeMessage);
        RuleFor(x => x.InvitationExpiryHours).Must(SettingDefinitions.InvitationHours.Allows).WithMessage(SettingDefinitions.InvitationHours.RangeMessage);
        RuleFor(x => x.TimeZone).Must(z => DisplayTimeZones.All.Contains(z)).WithMessage("Choose a time zone from the list.");
    }
}

public sealed class UpdateScanningSettingsRequestValidator : AbstractValidator<UpdateScanningSettingsRequest>
{
    public UpdateScanningSettingsRequestValidator()
    {
        RuleFor(x => x.DailyManualLimit).Must(SettingDefinitions.DailyManualLimit.Allows).WithMessage(SettingDefinitions.DailyManualLimit.RangeMessage);
        RuleFor(x => x.AutoIntervalHours).Must(SettingDefinitions.AutoIntervalHours.Allows).WithMessage(SettingDefinitions.AutoIntervalHours.RangeMessage);
        RuleFor(x => x.ParallelScans).Must(SettingDefinitions.ParallelScans.Allows).WithMessage(SettingDefinitions.ParallelScans.RangeMessage);
        RuleFor(x => x.DnsPerSecond).Must(SettingDefinitions.DnsPerSecond.Allows).WithMessage(SettingDefinitions.DnsPerSecond.RangeMessage);
        RuleFor(x => x.HttpPerSecond).Must(SettingDefinitions.HttpPerSecond.Allows).WithMessage(SettingDefinitions.HttpPerSecond.RangeMessage);
    }
}

/// <summary>The current values of one tab: stored rows first, then the defaults.</summary>
public sealed class SettingValues(IReadOnlyDictionary<string, PlatformSetting> stored, IReadOnlyDictionary<string, string> defaults)
{
    public bool IsStored(SettingDefinition definition) => stored.ContainsKey(definition.Key);

    public string Text(SettingDefinition definition) =>
        stored.TryGetValue(definition.Key, out var setting) ? setting.Value : Default(definition);

    /// <summary>The whole number in effect: an unreadable value gives the default, anything else is kept inside the limits.</summary>
    public int Number(SettingDefinition definition)
    {
        if (!TryNumber(Text(definition), out var value) && !TryNumber(Default(definition), out value))
        {
            value = definition.Min;
        }

        return Math.Clamp(value, definition.Min, definition.Max);
    }

    public bool Switch(SettingDefinition definition) =>
        bool.TryParse(Text(definition), out var value) ? value : bool.TryParse(Default(definition), out var fallback) && fallback;

    private string Default(SettingDefinition definition) => defaults.TryGetValue(definition.Key, out var value) ? value : string.Empty;

    private static bool TryNumber(string text, out int value) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
}

/// <summary>Loads settings with their defaults and saves only what really changed, with one audit entry per change.</summary>
public sealed class SettingsEditor(ISettingsStore settings, IAdminStore store, AdminContext context)
{
    public async Task<(SettingValues Values, LastChangeDto? LastChange)> LoadAsync(
        IReadOnlyList<SettingDefinition> definitions,
        IReadOnlyDictionary<string, string> defaults,
        CancellationToken cancellationToken)
    {
        var rows = await settings.GetSettingsAsync(definitions.Select(d => d.Key).ToList(), cancellationToken);
        var values = new SettingValues(rows.ToDictionary(r => r.Key, StringComparer.Ordinal), defaults);
        return (values, await LastChangeAsync(rows, cancellationToken));
    }

    /// <summary>
    /// Saves the values that differ from what is in effect now. A value that was not touched is not stored, so it
    /// keeps following the server's configuration.
    /// </summary>
    public async Task SaveAsync(
        IReadOnlyList<(SettingDefinition Definition, string Value)> requested,
        IReadOnlyDictionary<string, string> defaults,
        CancellationToken cancellationToken)
    {
        var rows = (await settings.GetSettingsAsync(requested.Select(r => r.Definition.Key).ToList(), cancellationToken))
            .ToDictionary(r => r.Key, StringComparer.Ordinal);
        var current = new SettingValues(rows, defaults);
        var changed = false;

        foreach (var (definition, value) in requested)
        {
            var before = InEffect(current, definition);
            if (before == value)
            {
                continue;
            }

            if (rows.TryGetValue(definition.Key, out var row))
            {
                row.SetValue(value);
            }
            else
            {
                settings.Add(PlatformSetting.Create(definition.Key, definition.Type, value, definition.Description));
            }

            context.Audit(null, "settings.changed", $"Platform setting changed: {definition.Label}: {Shown(definition, before)} → {Shown(definition, value)}", "setting");
            changed = true;
        }

        if (changed)
        {
            await store.SaveChangesAsync(cancellationToken);
        }
    }

    /// <summary>The latest change made by a person (seeded rows have no user).</summary>
    public async Task<LastChangeDto?> LastChangeAsync(IEnumerable<Entity> rows, CancellationToken cancellationToken)
    {
        var latest = rows.Where(r => r.UpdatedBy is not null).MaxBy(r => r.UpdatedAt);
        return latest?.UpdatedBy is { } userId
            ? new LastChangeDto(latest.UpdatedAt, await settings.GetUserNameAsync(userId, cancellationToken))
            : null;
    }

    private static string InEffect(SettingValues values, SettingDefinition definition) => definition.Type switch
    {
        SettingValueType.Integer => SettingText.Of(values.Number(definition)),
        SettingValueType.Boolean => SettingText.Of(values.Switch(definition)),
        _ => values.Text(definition),
    };

    private static string Shown(SettingDefinition definition, string value) =>
        definition.Type == SettingValueType.Boolean ? (value == "true" ? "on" : "off") : value;
}

/// <summary>How values are stored: invariant whole numbers and "true"/"false".</summary>
public static class SettingText
{
    public static string Of(int value) => value.ToString(CultureInfo.InvariantCulture);

    public static string Of(bool value) => value ? "true" : "false";
}

internal static class GeneralSettings
{
    public static readonly IReadOnlyDictionary<string, string> Defaults = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [GeneralSettingKeys.TrialDays] = SettingText.Of(SubscriptionTerms.TrialDays),
        [IdentitySettingKeys.InvitationExpiryHours] = "24",
        [GeneralSettingKeys.TimeZone] = DisplayTimeZones.Default,
    };
}

public sealed class GetGeneralSettingsHandler(SettingsEditor editor)
{
    public async Task<GeneralSettingsDto> HandleAsync(CancellationToken cancellationToken)
    {
        var (values, lastChange) = await editor.LoadAsync(SettingDefinitions.General, GeneralSettings.Defaults, cancellationToken);
        return new GeneralSettingsDto(
            values.Number(SettingDefinitions.TrialDays),
            values.Number(SettingDefinitions.InvitationHours),
            values.Text(SettingDefinitions.TimeZone),
            DisplayTimeZones.All,
            lastChange);
    }
}

public sealed class UpdateGeneralSettingsHandler(SettingsEditor editor, GetGeneralSettingsHandler read)
{
    public async Task<GeneralSettingsDto> HandleAsync(UpdateGeneralSettingsRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await editor.SaveAsync(
            [
                (SettingDefinitions.TrialDays, SettingText.Of(request.TrialDays)),
                (SettingDefinitions.InvitationHours, SettingText.Of(request.InvitationExpiryHours)),
                (SettingDefinitions.TimeZone, request.TimeZone),
            ],
            GeneralSettings.Defaults,
            cancellationToken);
        return await read.HandleAsync(cancellationToken);
    }
}

public sealed class GetScanningSettingsHandler(SettingsEditor editor, IScanningServerDefaults server)
{
    // Field names as the API sends them (camelCase), for the "Server default" hint.
    private static readonly (SettingDefinition Definition, string Field)[] Fields =
    [
        (SettingDefinitions.DailyManualLimit, "dailyManualLimit"),
        (SettingDefinitions.AutoScans, "autoScans"),
        (SettingDefinitions.AutoIntervalHours, "autoIntervalHours"),
        (SettingDefinitions.ParallelScans, "parallelScans"),
        (SettingDefinitions.DnsPerSecond, "dnsPerSecond"),
        (SettingDefinitions.HttpPerSecond, "httpPerSecond"),
        (SettingDefinitions.PortScan, "portScan"),
        (SettingDefinitions.WafProbe, "wafProbe"),
        (SettingDefinitions.IpLocation, "ipLocation"),
    ];

    public async Task<ScanningSettingsDto> HandleAsync(CancellationToken cancellationToken)
    {
        var (values, lastChange) = await editor.LoadAsync(SettingDefinitions.Scanning, server.Values, cancellationToken);
        return new ScanningSettingsDto(
            values.Number(SettingDefinitions.DailyManualLimit),
            values.Switch(SettingDefinitions.AutoScans),
            values.Number(SettingDefinitions.AutoIntervalHours),
            values.Number(SettingDefinitions.ParallelScans),
            values.Number(SettingDefinitions.DnsPerSecond),
            values.Number(SettingDefinitions.HttpPerSecond),
            values.Switch(SettingDefinitions.PortScan),
            values.Switch(SettingDefinitions.WafProbe),
            values.Switch(SettingDefinitions.IpLocation),
            Fields.Where(f => !values.IsStored(f.Definition)).Select(f => f.Field).ToList(),
            lastChange);
    }
}

public sealed class UpdateScanningSettingsHandler(SettingsEditor editor, IScanningServerDefaults server, GetScanningSettingsHandler read)
{
    public async Task<ScanningSettingsDto> HandleAsync(UpdateScanningSettingsRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await editor.SaveAsync(
            [
                (SettingDefinitions.DailyManualLimit, SettingText.Of(request.DailyManualLimit)),
                (SettingDefinitions.AutoScans, SettingText.Of(request.AutoScans)),
                (SettingDefinitions.AutoIntervalHours, SettingText.Of(request.AutoIntervalHours)),
                (SettingDefinitions.ParallelScans, SettingText.Of(request.ParallelScans)),
                (SettingDefinitions.DnsPerSecond, SettingText.Of(request.DnsPerSecond)),
                (SettingDefinitions.HttpPerSecond, SettingText.Of(request.HttpPerSecond)),
                (SettingDefinitions.PortScan, SettingText.Of(request.PortScan)),
                (SettingDefinitions.WafProbe, SettingText.Of(request.WafProbe)),
                (SettingDefinitions.IpLocation, SettingText.Of(request.IpLocation)),
            ],
            server.Values,
            cancellationToken);
        return await read.HandleAsync(cancellationToken);
    }
}