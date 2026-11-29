using Microsoft.Extensions.Caching.Hybrid;

using SolvoSky.Easm.Application.Common.Caching;

namespace SolvoSky.Easm.Infrastructure.Caching;

/// <summary>Environment part of every cache key and tag, e.g. <c>dev</c>, <c>stg</c>, <c>prod</c>.</summary>
internal sealed record CacheKeyPrefix(string Value)
{
    public static string FromEnvironment(string environmentName) => environmentName.ToLowerInvariant() switch
    {
        "development" => "dev",
        "staging" => "stg",
        "production" => "prod",
        var other => new string(other.Where(c => char.IsAsciiLetterOrDigit(c) || c == '-').ToArray()) is { Length: > 0 } cleaned
            ? cleaned
            : "env",
    };
}

/// <summary>
/// <see cref="IAppCache"/> on top of HybridCache: L1 in-process memory + L2 Redis, stampede protection and tags.
/// Redis failures are handled by HybridCache (falls back to L1/database), see foundation 13.
/// </summary>
internal sealed class HybridAppCache(HybridCache cache, CacheKeyPrefix prefix) : IAppCache
{
    public ValueTask<T> GetOrCreateAsync<T>(
        CacheKey key,
        Func<CancellationToken, ValueTask<T>> factory,
        CacheEntryOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(factory);
        ArgumentNullException.ThrowIfNull(options);

        var entryOptions = new HybridCacheEntryOptions
        {
            Expiration = options.Expiration,
            LocalCacheExpiration = options.LocalExpiration,
        };

        return cache.GetOrCreateAsync(key.ToKey(prefix.Value), factory, entryOptions, PrefixTags(options.Tags), cancellationToken);
    }

    public ValueTask RemoveAsync(CacheKey key, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        return cache.RemoveAsync(key.ToKey(prefix.Value), cancellationToken);
    }

    public ValueTask RemoveByTagAsync(string tag, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tag);
        return cache.RemoveByTagAsync(PrefixTag(tag), cancellationToken);
    }

    private string PrefixTag(string tag) => $"easm:{prefix.Value}:{tag}";

    private string[]? PrefixTags(IReadOnlyCollection<string>? tags) =>
        tags is null || tags.Count == 0 ? null : tags.Select(PrefixTag).ToArray();
}