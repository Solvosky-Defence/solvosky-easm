using System.Globalization;
using System.Security.Cryptography;
using System.Text;

using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;

using SolvoSky.Easm.Application.Authentication;
using SolvoSky.Easm.Infrastructure.Caching;

namespace SolvoSky.Easm.Infrastructure.Security;

/// <summary>
/// <see cref="IClientSignInThrottle"/> in the shared cache (Redis; in-process memory in Development). The key holds
/// the user ID and a hash of the address, never the address itself. If the cache is unreachable, sign-in keeps
/// working (fails open, logged): the CAPTCHA and the per-IP sign-in window still apply.
/// </summary>
internal sealed partial class DistributedSignInThrottle(
    IDistributedCache cache,
    CacheKeyPrefix prefix,
    ILogger<DistributedSignInThrottle> logger) : IClientSignInThrottle
{
    public async ValueTask<bool> IsBlockedAsync(Guid userId, string? clientIp, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var entry = await ReadAsync(Key(userId, clientIp), cancellationToken);
        return entry.BlockedUntil is { } until && now < until;
    }

    public async ValueTask RegisterFailureAsync(Guid userId, string? clientIp, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var key = Key(userId, clientIp);
        var entry = await ReadAsync(key, cancellationToken);
        var count = entry.Count + 1;
        DateTimeOffset? blockedUntil = null;
        if (count >= ClientSignInLimits.MaxFailures)
        {
            blockedUntil = now.Add(ClientSignInLimits.BlockDuration);
            count = 0;
        }

        var value = string.Create(CultureInfo.InvariantCulture, $"{count};{blockedUntil?.ToUnixTimeSeconds() ?? 0}");
        var lifetime = blockedUntil is not null ? ClientSignInLimits.BlockDuration : ClientSignInLimits.Window;
        await TryAsync(() => cache.SetStringAsync(key, value, new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = lifetime }, cancellationToken));
    }

    public async ValueTask ResetAsync(Guid userId, string? clientIp, CancellationToken cancellationToken) =>
        await TryAsync(() => cache.RemoveAsync(Key(userId, clientIp), cancellationToken));

    internal string Key(Guid userId, string? clientIp)
    {
        var address = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(clientIp ?? "unknown")))[..32];
        return $"{prefix.Value}:signin-fail:{userId:N}:{address}";
    }

    private async Task<(int Count, DateTimeOffset? BlockedUntil)> ReadAsync(string key, CancellationToken cancellationToken)
    {
        string? value = null;
        await TryAsync(async () => value = await cache.GetStringAsync(key, cancellationToken));
        var parts = value?.Split(';');
        if (parts is not { Length: 2 }
            || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var count)
            || !long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var until))
        {
            return (0, null);
        }

        return (count, until > 0 ? DateTimeOffset.FromUnixTimeSeconds(until) : null);
    }

    private async Task TryAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogCacheUnavailable(logger, exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Sign-in throttle cache unavailable; per-address sign-in limits are skipped")]
    private static partial void LogCacheUnavailable(ILogger logger, Exception exception);
}