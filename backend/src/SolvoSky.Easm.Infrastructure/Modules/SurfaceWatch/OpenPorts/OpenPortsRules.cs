using System.Globalization;

using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Evidence;

namespace SolvoSky.Easm.Infrastructure.Modules.SurfaceWatch.OpenPorts;

internal sealed record PortOutcome(string Key, string Title, RuleResult Rule, OpenPortEvidence Evidence);

/// <summary>Another open port on the same address (for the expanded row).</summary>
internal sealed record OpenPortPeer(int Port, string Service, string Risk);

/// <summary>
/// What the expanded row shows: the address and port, the service and how it was identified, every host name on
/// the address (up to <see cref="OpenPortsRules.MaxDetailHosts"/>; <see cref="TotalHosts"/> is the full count) and
/// the other ports open on the address in the same scan.
/// </summary>
internal sealed record OpenPortDetail(
    string Ip,
    int Port,
    string Service,
    string Protocol,
    string Identified,
    string? Banner,
    string Risk,
    IReadOnlyList<string> Hosts,
    int TotalHosts,
    IReadOnlyList<OpenPortPeer> OpenPorts);

/// <summary>Open Ports evidence: the usual table columns, cards and facets plus <see cref="Detail"/>.</summary>
internal sealed record OpenPortEvidence(
    string Summary,
    string? Grade,
    IReadOnlyDictionary<string, CellValue> Columns,
    IReadOnlyList<EvidenceCard> Checks,
    IReadOnlyDictionary<string, IReadOnlyList<string>> Facets,
    OpenPortDetail Detail);

/// <summary>
/// Open Ports rules: one finding per address and open TCP port. Risk comes from the service normally on that port
/// (<see cref="PortCatalog"/>); the service name is taken from the service's own greeting when it sent one
/// ("Verified"), else from the port number ("By port"). Databases, caches, Docker/etcd/Kubelet, Telnet, VNC and SMB
/// Critical; RDP, FTP, admin panels, brokers, file sharing High; SSH, plain HTTP, other web ports Medium; HTTPS,
/// mail and DNS Low.
/// </summary>
internal static class OpenPortsRules
{
    public const string Verified = "Verified";
    public const string ByPort = "By port";

    /// <summary>Host names kept per row for the expanded table (the evidence stays well under its size limit).</summary>
    public const int MaxDetailHosts = 500;

    /// <summary>
    /// An address that accepts connections on this many catalog ports or more is a firewall or "tarpit" answering on
    /// every port, not that many real services (a busy hosting server has about 17). Its ports are not reported.
    /// </summary>
    public const int AnswersAllThreshold = 25;

    /// <summary>Scan step note "addresses_answer_all_ports_{count}" (the CPanel shows it in plain words).</summary>
    public const string AnswersAllCode = "addresses_answer_all_ports_";

    public static string Key(int port) => $"tcp/{port.ToString(CultureInfo.InvariantCulture)}";

    /// <summary>True when the address answered on so many ports that they cannot be real services.</summary>
    public static bool AnswersOnEveryPort(int openPorts) => openPorts >= AnswersAllThreshold;

    /// <param name="openOnAddress">All ports found open on the address in this scan (this one included).</param>
    public static PortOutcome Evaluate(string ip, PortResult result, IReadOnlyList<string> hosts, IReadOnlyList<PortResult>? openOnAddress = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ip);
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(hosts);
        var info = PortCatalog.Info(result.Port);
        var service = result.Service ?? info.Service;
        var identified = result.Service is null ? ByPort : Verified;
        var port = result.Port.ToString(CultureInfo.InvariantCulture);
        var tone = info.Risk switch
        {
            FindingSeverity.Critical or FindingSeverity.High => Tone.Bad,
            FindingSeverity.Medium => Tone.Warn,
            _ => Tone.Neutral,
        };

        var shownHosts = hosts.Take(10).ToList();
        var columns = new Dictionary<string, CellValue>(StringComparer.Ordinal)
        {
            ["asset"] = new(ip, Tone.Neutral),
            ["hosts"] = new(shownHosts.Count == 0 ? "—" : string.Join(", ", shownHosts), Tone.Neutral, shownHosts.Count == 0 ? null : shownHosts),
            ["port"] = new(port, tone),
            ["service"] = new(service, Tone.Neutral),
            ["protocol"] = new("TCP", Tone.Neutral),
        };
        var facets = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["service"] = [service],
            ["identified"] = [identified],
            ["serviceClass"] = [info.Common ? "Common" : "Other"],
        };

        var lines = new List<string>
        {
            $"{ip}:{port}/tcp is open to the internet.",
            identified == Verified ? $"Service confirmed by its greeting: {service}." : $"Service guessed from the port number: {service} (the service sent no greeting).",
        };
        if (result.Banner is not null)
        {
            lines.Add($"Greeting: {result.Banner}");
        }

        if (hosts.Count > 0)
        {
            lines.Add($"Host names on this address: {string.Join(", ", hosts.Take(10))}{(hosts.Count > 10 ? " …" : string.Empty)}");
        }

        lines.Add(info.Impact);
        var recommendation = info.Risk >= FindingSeverity.Medium
            ? "Close this port to the internet with the firewall, or allow it only from known addresses or a VPN. If the service is not needed, switch it off."
            : "No change indicated by this check; keep the service patched.";
        var card = new EvidenceCard($"Port {port} ({service})", info.Risk.ToString(), tone, lines, result.Banner is null ? [] : [result.Banner], recommendation);
        var summary = $"{service} on port {port}";
        var note = $"{service} open to the internet";
        var peers = (openOnAddress ?? [result])
            .Where(r => r.Open)
            .DistinctBy(r => r.Port)
            .OrderBy(r => r.Port)
            .Select(r => new OpenPortPeer(r.Port, r.Service ?? PortCatalog.Info(r.Port).Service, PortCatalog.Info(r.Port).Risk.ToString()))
            .ToList();
        var detail = new OpenPortDetail(ip, result.Port, service, "TCP", identified, result.Banner, info.Risk.ToString(), hosts.Take(MaxDetailHosts).ToList(), hosts.Count, peers);
        return new PortOutcome(Key(result.Port), $"{ip}:{port}/tcp {service}", new RuleResult(info.Risk, note), new OpenPortEvidence(summary, null, columns, [card], facets, detail));
    }
}