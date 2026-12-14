using System.Net;
using System.Security.Cryptography;
using System.Text;

using Microsoft.Extensions.Options;

using SolvoSky.Easm.Api.Configuration;

namespace SolvoSky.Easm.Api.Middleware;

/// <summary>
/// Security audit 2026-12-14 (X-cd5a5a3e99): uses the visitor's real address for rate limits and sign-in records when
/// the request came through the frontend proxy. Runs right after the forwarded headers. The client address is taken
/// from the proxy's header only when the request carries the shared secret (constant-time check); the secret header is
/// removed so it never reaches logs or controllers.
/// </summary>
public sealed class FrontendProxyClientIpMiddleware(RequestDelegate next, IOptions<FrontendProxySettings> options)
{
    private readonly FrontendProxySettings _settings = options.Value;
    private readonly byte[] _secret = Encoding.UTF8.GetBytes(options.Value.SharedSecret);

    public Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var headers = context.Request.Headers;
        if (headers.TryGetValue(_settings.SecretHeader, out var presented))
        {
            headers.Remove(_settings.SecretHeader);
            if (_settings.Enabled && presented.Count == 1 && IsSecret(presented[0]) && TryReadClientIp(headers, out var address))
            {
                context.Connection.RemoteIpAddress = address;
            }
        }

        return next(context);
    }

    private bool IsSecret(string? value) =>
        value is not null && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(value), _secret);

    private bool TryReadClientIp(IHeaderDictionary headers, out IPAddress? address)
    {
        address = null;
        return headers.TryGetValue(_settings.ClientIpHeader, out var values)
               && values.Count == 1
               && IPAddress.TryParse(values[0]?.Trim(), out address);
    }
}