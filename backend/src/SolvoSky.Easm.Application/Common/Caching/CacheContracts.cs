namespace SolvoSky.Easm.Application.Common.Caching;

/// <summary>
/// Application-facing cache (docs/foundation/13-caching.md). Implemented with HybridCache (memory + Redis)
/// in Infrastructure. Keys are always built with <see cref="CacheKey"/>, so organisation data can never share
/// a key with another organisation.
/// Never cache: secrets, tokens, revealed sensitive values, authorization decisions, live scan progress.
/// Factories may run outside the caller's request context: read tenant data in them only with an explicit
/// organisation condition, never through the ambient tenant filter.
/// </summary>
public interface IAppCache
{
    ValueTask<T> GetOrCreateAsync<T>(
        CacheKey key,
        Func<CancellationToken, ValueTask<T>> factory,
        CacheEntryOptions options,
        CancellationToken cancellationToken = default);

    ValueTask RemoveAsync(CacheKey key, CancellationToken cancellationToken = default);

    /// <summary>Invalidates every entry stored with this tag (see <see cref="CacheTags"/>).</summary>
    ValueTask RemoveByTagAsync(string tag, CancellationToken cancellationToken = default);
}

/// <param name="Expiration">Lifetime in the shared (Redis) cache.</param>
/// <param name="LocalExpiration">Lifetime in the in-process cache; keep short so API instances converge quickly.</param>
/// <param name="Tags">Tags for group invalidation, built with <see cref="CacheTags"/>.</param>
public sealed record CacheEntryOptions(TimeSpan Expiration, TimeSpan LocalExpiration, IReadOnlyCollection<string>? Tags = null)
{
    public TimeSpan Expiration { get; } = Expiration > TimeSpan.Zero
        ? Expiration
        : throw new ArgumentOutOfRangeException(nameof(Expiration), "Expiration must be positive.");

    public TimeSpan LocalExpiration { get; } = LocalExpiration > TimeSpan.Zero && LocalExpiration <= Expiration
        ? LocalExpiration
        : throw new ArgumentOutOfRangeException(nameof(LocalExpiration), "Local expiration must be positive and not longer than Expiration.");
}