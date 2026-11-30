using System.Net;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using SolvoSky.Easm.Application.Identity;
using SolvoSky.Easm.Infrastructure.Security;

namespace SolvoSky.Easm.UnitTests.Identity;

public sealed class PasswordPolicyTests
{
    private const string Strong = "violet-harbour-lamp-93";

    private sealed class FakeCommonList(params string[] entries) : ICommonPasswordList
    {
        public bool Contains(string password) => entries.Contains(password.ToLowerInvariant());
    }

    private sealed class FakeBreachChecker(BreachCheckResult result) : IBreachedPasswordChecker
    {
        public int Calls { get; private set; }

        public Task<BreachCheckResult> CheckAsync(string password, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(result);
        }
    }

    private static PasswordPolicy Policy(BreachCheckResult breach = BreachCheckResult.NotFound, params string[] common) =>
        new(new FakeCommonList(common), new FakeBreachChecker(breach));

    private static async Task<IEnumerable<string>> Codes(PasswordPolicy policy, string? password, string? email = "jane.doe@example.com", string? org = "Example Bank") =>
        (await policy.ValidateAsync(password, email, org, CancellationToken.None)).Select(v => v.Code);

    [Fact]
    public async Task StrongPassword_IsAccepted()
    {
        (await Codes(Policy(), Strong)).ShouldBeEmpty();
    }

    [Fact]
    public async Task LongPassphraseWithSpacesAndUnicode_IsAccepted()
    {
        (await Codes(Policy(), "मेरा पासवर्ड बहुत लंबा है 7")).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Short1!")]
    [InlineData("elevenchars")]
    public async Task TooShort_IsRejected(string? password)
    {
        (await Codes(Policy(), password)).ShouldContain("password_too_short");
    }

    [Fact]
    public async Task TooLong_IsRejected()
    {
        (await Codes(Policy(), new string('x', 120) + "-abcdefghi")).ShouldContain("password_too_long");
    }

    [Fact]
    public async Task RepeatedCharacter_IsRejected()
    {
        (await Codes(Policy(), "aaaaaaaaaaaaaa")).ShouldContain("password_repeated_character");
    }

    [Fact]
    public async Task CommonPassword_IsRejectedCaseInsensitively()
    {
        (await Codes(Policy(BreachCheckResult.NotFound, "password1234"), "PassWord1234")).ShouldContain("password_common");
    }

    [Theory]
    [InlineData("jane.doe-secret-2026")]
    [InlineData("my-example-secret-99")]
    [InlineData("SolvoSky-is-great-1")]
    public async Task PersonalOrProductNames_AreRejected(string password)
    {
        (await Codes(Policy(), password)).ShouldContain("password_contains_personal_info");
    }

    [Fact]
    public async Task BreachedPassword_IsRejected()
    {
        (await Codes(Policy(BreachCheckResult.Breached), Strong)).ShouldContain("password_breached");
    }

    [Fact]
    public async Task BreachServiceUnavailable_FailsOpenButLocalRulesStillApply()
    {
        (await Codes(Policy(BreachCheckResult.Unavailable), Strong)).ShouldBeEmpty();
        (await Codes(Policy(BreachCheckResult.Unavailable), "short")).ShouldContain("password_too_short");
    }

    [Fact]
    public async Task BreachService_IsNotCalledWhenLocalRulesFail()
    {
        var checker = new FakeBreachChecker(BreachCheckResult.Breached);
        var policy = new PasswordPolicy(new FakeCommonList(), checker);

        await policy.ValidateAsync("short", null, null, CancellationToken.None);

        checker.Calls.ShouldBe(0);
    }
}

public sealed class IdentityPasswordHasherTests
{
    private readonly IdentityPasswordHasher _hasher = new();

    [Fact]
    public void Hash_IsSaltedAndVerifies()
    {
        var first = _hasher.Hash("correct horse battery");
        var second = _hasher.Hash("correct horse battery");

        first.ShouldNotBe(second);
        first.ShouldNotContain("correct");
        _hasher.Verify(first, "correct horse battery").ShouldBe(PasswordVerification.Success);
    }

    [Theory]
    [InlineData("wrong password")]
    [InlineData("")]
    public void Verify_FailsForWrongPassword(string attempt)
    {
        var hash = _hasher.Hash("correct horse battery");

        _hasher.Verify(hash, attempt).ShouldBe(PasswordVerification.Failed);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-base64-$$$")]
    [InlineData("AQAAAA==")]
    public void Verify_FailsForCorruptHashes(string hash)
    {
        _hasher.Verify(hash, "anything").ShouldBe(PasswordVerification.Failed);
    }
}

public sealed class CommonPasswordListTests
{
    [Fact]
    public void EmbeddedList_LoadsAndMatchesCaseInsensitively()
    {
        var list = new EmbeddedCommonPasswordList();

        EmbeddedCommonPasswordList.Count.ShouldBeGreaterThan(100);
        list.Contains("Password1234").ShouldBeTrue();
        list.Contains("violet-harbour-lamp-93").ShouldBeFalse();
        list.Contains("# Very common passwords").ShouldBeFalse();
    }
}

public sealed class PwnedPasswordsCheckerTests
{
    // SHA-1("password") = 5BAA61E4C9B93F3F0682250B6CF8331B7EE68FD8
    private const string PasswordSuffix = "1E4C9B93F3F0682250B6CF8331B7EE68FD8";

    private sealed class StubHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequest = request;
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
        }
    }

    private static (PwnedPasswordsChecker Checker, StubHandler Handler) Create(HttpStatusCode status, string body, bool enabled = true)
    {
        var handler = new StubHandler(status, body);
        var http = new HttpClient(handler) { BaseAddress = new Uri("https://api.pwnedpasswords.com/") };
        var checker = new PwnedPasswordsChecker(
            http,
            Options.Create(new PasswordPolicySettings { CheckBreachedPasswords = enabled }),
            NullLogger<PwnedPasswordsChecker>.Instance);
        return (checker, handler);
    }

    [Fact]
    public void HashParts_SplitsUpperCaseSha1()
    {
        var (prefix, suffix) = PwnedPasswordsChecker.HashParts("password");

        prefix.ShouldBe("5BAA6");
        suffix.ShouldBe(PasswordSuffix);
    }

    [Fact]
    public async Task SendsOnlyThePrefixWithPadding()
    {
        var (checker, handler) = Create(HttpStatusCode.OK, $"{PasswordSuffix}:3861493\r\n");

        var result = await checker.CheckAsync("password", CancellationToken.None);

        result.ShouldBe(BreachCheckResult.Breached);
        handler.LastRequest!.RequestUri!.ToString().ShouldBe("https://api.pwnedpasswords.com/range/5BAA6");
        handler.LastRequest.Headers.GetValues("Add-Padding").ShouldBe(new[] { "true" });
    }

    [Fact]
    public async Task PaddingEntryWithZeroCount_IsNotABreach()
    {
        var (checker, _) = Create(HttpStatusCode.OK, $"0018A45C4D1DEF81644B54AB7F969B88D65:1\r\n{PasswordSuffix}:0\r\n");

        (await checker.CheckAsync("password", CancellationToken.None)).ShouldBe(BreachCheckResult.NotFound);
    }

    [Fact]
    public async Task ServerError_IsUnavailable()
    {
        var (checker, _) = Create(HttpStatusCode.ServiceUnavailable, string.Empty);

        (await checker.CheckAsync("password", CancellationToken.None)).ShouldBe(BreachCheckResult.Unavailable);
    }

    [Fact]
    public async Task Disabled_DoesNotCallTheService()
    {
        var (checker, handler) = Create(HttpStatusCode.OK, $"{PasswordSuffix}:5", enabled: false);

        (await checker.CheckAsync("password", CancellationToken.None)).ShouldBe(BreachCheckResult.NotFound);
        handler.LastRequest.ShouldBeNull();
    }
}