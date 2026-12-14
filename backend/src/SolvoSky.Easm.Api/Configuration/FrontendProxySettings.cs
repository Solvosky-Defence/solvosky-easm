namespace SolvoSky.Easm.Api.Configuration;

/// <summary>
/// Section <c>FrontendProxy</c>: the frontend host (Vercel) that passes /api/* on to this API. All users arrive from a
/// few shared Vercel addresses, so per-IP limits would treat them as one client. Vercel sends the visitor's address
/// in <see cref="ClientIpHeader"/> and, configured in frontend/vercel.json, a shared secret in
/// <see cref="SecretHeader"/>. Only a request carrying that secret may set the client address; anyone else (a direct
/// call to the API) keeps the address the load balancer saw. Empty <see cref="SharedSecret"/> = off.
/// </summary>
public sealed class FrontendProxySettings
{
    public const string SectionName = "FrontendProxy";

    public const int MinimumSecretLength = 32;

    /// <summary>Long random value, the same as ORIGIN_SECRET in the Vercel project. A secret: never in git.</summary>
    public string SharedSecret { get; set; } = string.Empty;

    public string SecretHeader { get; set; } = "X-Origin-Secret";

    /// <summary>Header in which the proxy passes the visitor's address (Vercel overwrites any value the browser sends).</summary>
    public string ClientIpHeader { get; set; } = "X-Real-IP";

    public bool Enabled => SharedSecret.Length > 0;

    public static bool IsValid(FrontendProxySettings settings) =>
        (settings.SharedSecret.Length == 0 || settings.SharedSecret.Length >= MinimumSecretLength)
        && IsHeaderName(settings.SecretHeader)
        && IsHeaderName(settings.ClientIpHeader);

    private static bool IsHeaderName(string value) =>
        value.Length is > 0 and <= 64 && value.All(c => char.IsAsciiLetterOrDigit(c) || c == '-');
}