using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using SolvoSky.Easm.Application.Authentication;
using SolvoSky.Easm.Infrastructure.Caching;
using SolvoSky.Easm.Infrastructure.Security;

namespace SolvoSky.Easm.UnitTests.Identity;

public sealed class ClientSignInThrottleTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);

    private static DistributedSignInThrottle CreateThrottle(IDistributedCache? cache = null) =>
        new(
            cache ?? new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions())),
            new CacheKeyPrefix("test"),
            NullLogger<DistributedSignInThrottle>.Instance);

    [Fact]
    public async Task FiveFailures_BlockOnlyThatUserAndAddress_OtherAddressesStayFree()
    {
        var throttle = CreateThrottle();
        var victim = Guid.NewGuid();
        var otherUser = Guid.NewGuid();
        const string attackerIp = "198.51.100.10";
        const string ownerIp = "203.0.113.20";

        for (var i = 0; i < ClientSignInLimits.MaxFailures - 1; i++)
        {
            await throttle.RegisterFailureAsync(victim, attackerIp, Now.AddSeconds(i), CancellationToken.None);
            (await throttle.IsBlockedAsync(victim, attackerIp, Now.AddSeconds(i), CancellationToken.None)).ShouldBeFalse();
        }

        // 5th wrong password blocks only (victim, attackerIp) for 15 minutes.
        await throttle.RegisterFailureAsync(victim, attackerIp, Now.AddSeconds(10), CancellationToken.None);

        (await throttle.IsBlockedAsync(victim, attackerIp, Now.AddMinutes(5), CancellationToken.None)).ShouldBeTrue();
        (await throttle.IsBlockedAsync(victim, ownerIp, Now.AddMinutes(5), CancellationToken.None)).ShouldBeFalse();
        (await throttle.IsBlockedAsync(otherUser, attackerIp, Now.AddMinutes(5), CancellationToken.None)).ShouldBeFalse();

        // After the 15-minute block window ends, the address is allowed again.
        (await throttle.IsBlockedAsync(victim, attackerIp, Now.AddSeconds(10).Add(ClientSignInLimits.BlockDuration), CancellationToken.None)).ShouldBeFalse();
    }

    [Fact]
    public async Task Reset_ClearsFailures_SoTheNextWrongAttemptDoesNotImmediatelyBlock()
    {
        var throttle = CreateThrottle();
        var user = Guid.NewGuid();
        const string ip = "203.0.113.5";

        for (var i = 0; i < ClientSignInLimits.MaxFailures - 1; i++)
        {
            await throttle.RegisterFailureAsync(user, ip, Now, CancellationToken.None);
        }

        await throttle.ResetAsync(user, ip, CancellationToken.None);
        await throttle.RegisterFailureAsync(user, ip, Now, CancellationToken.None);

        (await throttle.IsBlockedAsync(user, ip, Now, CancellationToken.None)).ShouldBeFalse();
    }

    [Fact]
    public void Key_HashesAddress_AndNeverStoresRawIp()
    {
        var throttle = CreateThrottle();
        var user = Guid.NewGuid();
        const string ip = "203.0.113.42";

        var key = throttle.Key(user, ip);

        key.ShouldStartWith($"test:signin-fail:{user:N}:");
        key.ShouldNotContain(ip);
        throttle.Key(user, ip).ShouldBe(key);
        throttle.Key(user, "203.0.113.43").ShouldNotBe(key);
    }

    [Fact]
    public async Task CacheFailure_FailsOpen_WithoutThrowing()
    {
        var throttle = CreateThrottle(new BrokenCache());
        var user = Guid.NewGuid();

        await throttle.RegisterFailureAsync(user, "203.0.113.9", Now, CancellationToken.None);
        (await throttle.IsBlockedAsync(user, "203.0.113.9", Now, CancellationToken.None)).ShouldBeFalse();
        await throttle.ResetAsync(user, "203.0.113.9", CancellationToken.None);
    }

    private sealed class BrokenCache : IDistributedCache
    {
        public byte[]? Get(string key) => throw new InvalidOperationException("Cache down");
        public Task<byte[]?> GetAsync(string key, CancellationToken token = default) => throw new InvalidOperationException("Cache down");
        public void Refresh(string key) => throw new InvalidOperationException("Cache down");
        public Task RefreshAsync(string key, CancellationToken token = default) => throw new InvalidOperationException("Cache down");
        public void Remove(string key) => throw new InvalidOperationException("Cache down");
        public Task RemoveAsync(string key, CancellationToken token = default) => throw new InvalidOperationException("Cache down");
        public void Set(string key, byte[] value, DistributedCacheEntryOptions options) => throw new InvalidOperationException("Cache down");
        public Task SetAsync(string key, byte[] value, DistributedCacheEntryOptions options, CancellationToken token = default) => throw new InvalidOperationException("Cache down");
    }
}