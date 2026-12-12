using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

using SolvoSky.Easm.Infrastructure.Modules.VulnIntel.Vulnerabilities;
using SolvoSky.Easm.Infrastructure.Scanning;

namespace SolvoSky.Easm.Infrastructure.Modules.VulnIntel.Libraries;

/// <summary>
/// The latest released version of a library from the public npm registry (only the package name is sent). Kept in
/// memory for a day; when the registry does not answer, the library's age is simply not judged.
/// </summary>
internal sealed partial class NpmRegistry(IHttpClientFactory httpClients)
{
    public const string HttpClientName = "scanner-npm";
    private const string Endpoint = "https://registry.npmjs.org/";
    private const int MaxBytes = 512 * 1024;
    private static readonly TimeSpan CacheFor = TimeSpan.FromHours(24);

    private readonly ConcurrentDictionary<string, (DateTimeOffset At, string? Version)> cache = new(StringComparer.Ordinal);

    [GeneratedRegex("^(?:@[a-z0-9-~][a-z0-9-._~]{0,100}/)?[a-z0-9-~][a-z0-9-._~]{0,100}$", RegexOptions.CultureInvariant, 200)]
    private static partial Regex PackageName();

    /// <summary>The latest version, or null when it is not known.</summary>
    public async Task<string?> LatestAsync(JsLibrary library, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(library);
        if (cache.TryGetValue(library.Package, out var cached) && now - cached.At < CacheFor)
        {
            return cached.Version;
        }

        var latest = await ReadAsync(library.Package, cancellationToken).ConfigureAwait(false);
        if (latest is not null || cached.Version is null)
        {
            cache[library.Package] = (now, latest);
        }

        return latest ?? cached.Version;
    }

    /// <summary>The registry address of a package's latest release (a scoped name keeps its "@" and encodes its "/").</summary>
    internal static Uri? AddressOf(string package) =>
        PackageName().IsMatch(package) ? new Uri($"{Endpoint}{package.Replace("/", "%2F", StringComparison.Ordinal)}/latest") : null;

    private async Task<string?> ReadAsync(string package, CancellationToken cancellationToken)
    {
        if (AddressOf(package) is not { } address)
        {
            return null;
        }

        try
        {
            using var response = await httpClients.CreateClient(HttpClientName).GetAsync(address, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode != HttpStatusCode.OK
                || await OutboundSafety.ReadLimitedAsync(response.Content, MaxBytes, cancellationToken).ConfigureAwait(false) is not { } body)
            {
                return null;
            }

            using var document = JsonDocument.Parse(body, new JsonDocumentOptions { MaxDepth = 32 });
            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("version", out var version) && version.ValueKind == JsonValueKind.String
                && OutboundSafety.CleanText(version.GetString(), 40) is { } text && SoftwareVersion.IsVersion(text)
                    ? text
                    : null;
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or JsonException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return null;
        }
    }
}