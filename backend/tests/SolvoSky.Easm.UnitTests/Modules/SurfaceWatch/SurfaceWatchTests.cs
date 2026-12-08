using System.Net.Sockets;

using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Modules.SurfaceWatch.CertPulse;
using SolvoSky.Easm.Infrastructure.Modules.SurfaceWatch.HeaderHealth;
using SolvoSky.Easm.Infrastructure.Scanning.Http;

namespace SolvoSky.Easm.UnitTests.Modules.SurfaceWatch;

/// <summary>SurfaceWatch: Header Health and CertPulse rules.</summary>
public sealed class SurfaceWatchTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 4, 6, 0, 0, TimeSpan.Zero);

    private static readonly Dictionary<string, string> GoodHeaders = new(StringComparer.Ordinal)
    {
        ["content-type"] = "text/html; charset=utf-8",
        ["strict-transport-security"] = "max-age=31536000; includeSubDomains",
        ["content-security-policy"] = "default-src 'self'; script-src 'self' 'nonce-r4nd0m'; frame-ancestors 'none'",
        ["x-content-type-options"] = "nosniff",
        ["referrer-policy"] = "strict-origin-when-cross-origin",
        ["permissions-policy"] = "camera=(), microphone=()",
        ["cross-origin-opener-policy"] = "same-origin",
        ["cross-origin-resource-policy"] = "same-origin",
        ["server"] = "nginx",
    };

    private static PageResult Page(Dictionary<string, string> headers, string url = "https://www.example.com/", int? status = 200, string? redirectsTo = null, string html = "<html></html>") =>
        new(new Uri(url), status, headers, [], html, redirectsTo, null, null);

    private static Dictionary<string, string> With(params (string Name, string? Value)[] changes)
    {
        var headers = new Dictionary<string, string>(GoodHeaders, StringComparer.Ordinal);
        foreach (var (name, value) in changes)
        {
            if (value is null)
            {
                headers.Remove(name);
            }
            else
            {
                headers[name] = value;
            }
        }

        return headers;
    }

    [Fact]
    public void HeaderHealth_AllHeadersSet_IsOneAPlusRow()
    {
        var report = HeaderRules.Evaluate("www.example.com", Page(GoodHeaders));

        report.Grade.ShouldBe("A+");
        var outcome = HeaderRules.Outcomes(report).ShouldHaveSingleItem();
        outcome.Key.ShouldBe(HeaderRules.AllSetKey);
        outcome.Rule.Severity.ShouldBe(FindingSeverity.Low);
        outcome.Evidence.Facets!["aplusSite"].ShouldBe(["www.example.com"]);
        outcome.Evidence.Facets!.ContainsKey("header").ShouldBeFalse();
    }

    [Fact]
    public void HeaderHealth_MissingHeaders_AreJudgedBySeverity()
    {
        var report = HeaderRules.Evaluate("blog.example.com", Page(new Dictionary<string, string>(StringComparer.Ordinal) { ["content-type"] = "text/html", ["x-powered-by"] = "PHP/8.1.2" }));
        var issues = report.Issues.ToDictionary(i => i.Key, StringComparer.Ordinal);

        issues["strict_transport_security"].Severity.ShouldBe(FindingSeverity.High);
        issues["content_security_policy"].Severity.ShouldBe(FindingSeverity.High);
        issues["x_frame_options"].Severity.ShouldBe(FindingSeverity.Medium);
        issues["x_content_type_options"].Severity.ShouldBe(FindingSeverity.Low);
        issues["x_powered_by"].Check.ShouldBe(HeaderRules.Weak);
        report.Grade.ShouldBe("F");

        var outcomes = HeaderRules.Outcomes(report);
        outcomes.Count.ShouldBe(report.Issues.Count);
        outcomes[0].Evidence.Facets!["vulnerableSite"].ShouldBe(["blog.example.com"]); // once per site, on its first row
        outcomes.Skip(1).ShouldAllBe(o => !o.Evidence.Facets!.ContainsKey("vulnerableSite"));
    }

    [Fact]
    public void HeaderHealth_WeakValues_AreReported()
    {
        var report = HeaderRules.Evaluate("www.example.com", Page(With(
            ("strict-transport-security", "max-age=172800"),
            ("content-security-policy", "default-src 'self'; script-src 'self' 'unsafe-inline'"),
            ("x-frame-options", "ALLOW-FROM https://partner.example"),
            ("referrer-policy", "unsafe-url"),
            ("server", "Apache/2.4.41 (Ubuntu)"))));
        var issues = report.Issues.ToDictionary(i => i.Key, StringComparer.Ordinal);

        issues["strict_transport_security"].Check.ShouldBe(HeaderRules.Weak);
        issues["strict_transport_security"].Impact.ShouldContain("2 days");
        issues["content_security_policy"].Impact.ShouldContain("'unsafe-inline'");
        issues["x_frame_options"].Severity.ShouldBe(FindingSeverity.Medium); // no frame-ancestors any more
        issues["referrer_policy"].Severity.ShouldBe(FindingSeverity.Medium);
        issues["server"].Observed.ShouldBe("Apache/2.4.41 (Ubuntu)");
    }

    [Fact]
    public void HeaderHealth_InlineScriptsWithANonce_AndFrameAncestors_Pass()
    {
        var report = HeaderRules.Evaluate("www.example.com", Page(With(
            ("content-security-policy", "script-src 'self' 'unsafe-inline' 'nonce-abc'; frame-ancestors 'self'; default-src 'self'"),
            ("x-frame-options", null))));

        report.Issues.ShouldBeEmpty();
    }

    [Fact]
    public void HeaderHealth_PlainHttp_ErrorPagesAndForeignRedirects()
    {
        HeaderRules.Evaluate("www.example.com", Page(GoodHeaders, "http://www.example.com/"))
            .Issues.Single(i => i.Key == "strict_transport_security").Severity.ShouldBe(FindingSeverity.High);
        HeaderRules.Evaluate("www.example.com", Page(GoodHeaders, status: 503)).Evaluated.ShouldBeFalse();
        HeaderRules.Evaluate("www.example.com", Page(GoodHeaders, status: 302, redirectsTo: "login.other.com")).Evaluated.ShouldBeFalse();
        HeaderRules.Evaluate("www.example.com", PageResult.Failed("timeout")).Evaluated.ShouldBeFalse();
        HeaderRules.Outcomes(HeaderRules.Evaluate("www.example.com", PageResult.Failed("timeout"))).ShouldBeEmpty();
    }

    [Fact]
    public void HeaderHealth_StrictCsp_WithStrictDynamic_Passes()
    {
        // The recommended "strict CSP": https: and 'unsafe-inline' are only a fallback for old browsers.
        var strict = HeaderRules.Evaluate("www.example.com", Page(With(
            ("content-security-policy", "object-src 'none'; script-src 'nonce-r4nd0m' 'strict-dynamic' https: 'unsafe-inline'; base-uri 'none'; frame-ancestors 'none'"))));
        strict.Issues.ShouldBeEmpty();

        // Without 'strict-dynamic' the same https: source allows scripts from any site.
        var open = HeaderRules.Evaluate("www.example.com", Page(With(
            ("content-security-policy", "default-src 'self'; script-src 'self' https:; frame-ancestors 'none'"))));
        open.Issues.Single(i => i.Key == "content_security_policy").Impact.ShouldContain("any site");
    }

    [Fact]
    public void HeaderHealth_MetaCsp_IsReadWithQuotes_ButFrameAncestorsThereDoesNotProtect()
    {
        var html = """<html><head><meta content="default-src 'self'; script-src 'self'; frame-ancestors 'none'" http-equiv="Content-Security-Policy"></head></html>""";
        var report = HeaderRules.Evaluate("www.example.com", Page(With(("content-security-policy", null), ("x-frame-options", null)), html: html));
        var issues = report.Issues.ToDictionary(i => i.Key, StringComparer.Ordinal);

        issues.ContainsKey("content_security_policy").ShouldBeFalse(); // 'self' inside the quotes is read correctly
        issues["x_frame_options"].Check.ShouldBe(HeaderRules.Missing); // browsers ignore frame-ancestors in <meta>
    }

    [Fact]
    public void HeaderHealth_MetaCsp_SingleQuotedAndReportOnlyTags()
    {
        var single = """<meta http-equiv='content-security-policy' content='default-src "self"'>""";
        HeaderRules.Evaluate("www.example.com", Page(With(("content-security-policy", null)), html: single))
            .Issues.ShouldNotContain(i => i.Key == "content_security_policy" && i.Check == HeaderRules.Missing);

        var reportOnly = """<meta http-equiv="Content-Security-Policy-Report-Only" content="default-src 'self'">""";
        HeaderRules.Evaluate("www.example.com", Page(With(("content-security-policy", null)), html: reportOnly))
            .Issues.Single(i => i.Key == "content_security_policy").Check.ShouldBe(HeaderRules.Missing);
    }

    [Fact]
    public void HeaderHealth_RepeatedHeaders_AreReadLikeBrowsers()
    {
        var repeated = HeaderRules.Evaluate("www.example.com", Page(With(
            ("strict-transport-security", "max-age=31536000; includeSubDomains, max-age=31536000"),
            ("x-content-type-options", "nosniff, nosniff"),
            ("content-security-policy", "default-src 'self'"),
            ("x-frame-options", "DENY, deny"))));
        repeated.Issues.ShouldBeEmpty();

        var conflicting = HeaderRules.Evaluate("www.example.com", Page(With(
            ("content-security-policy", "default-src 'self'"),
            ("x-frame-options", "DENY, SAMEORIGIN"))));
        conflicting.Issues.Single(i => i.Key == "x_frame_options").Check.ShouldBe(HeaderRules.Weak);
    }

    [Theory]
    [InlineData(401, "blocked")]
    [InlineData(403, "blocked")]
    [InlineData(429, "rate_limited")]
    [InlineData(404, "error_page")]
    [InlineData(502, "server_error")]
    [InlineData(503, "server_error")]
    public void HeaderHealth_BlockAndErrorPages_AreNotJudged_WithTheReason(int status, string reason)
    {
        var report = HeaderRules.Evaluate("www.example.com", Page(GoodHeaders, status: status));

        report.Evaluated.ShouldBeFalse();
        report.SkipReason.ShouldBe(reason);
        HeaderRules.Outcomes(report).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("max-age=31536000; includeSubDomains", 31536000L)]
    [InlineData("includeSubDomains; max-age=\"600\"", 600L)]
    [InlineData("max-age=abc", null)]
    [InlineData("includeSubDomains", null)]
    public void HeaderHealth_ReadsHstsMaxAge(string value, long? expected) => HeaderRules.HstsMaxAge(value).ShouldBe(expected);

    private static TlsObservation Certificate(int daysLeft, bool mismatch = false, bool partial = false, bool selfSigned = false, string protocol = "TLS 1.3", int keySize = 2048) =>
        new(true, protocol, "www.example.com", ["www.example.com"], "Let's Encrypt", Now.AddDays(-60), Now.AddDays(daysLeft).AddHours(1),
            mismatch, selfSigned, false, partial, "RSA", keySize, "sha256RSA", "AB");

    [Fact]
    public void CertPulse_ValidCertificate_IsProtected()
    {
        var outcome = CertRules.Evaluate("www.example.com", Certificate(90), Now);

        outcome.Rule.Severity.ShouldBe(FindingSeverity.Low);
        outcome.Evidence.Facets!["certState"].ShouldBe([CertRules.Valid]);
        outcome.Evidence.Columns["ssl"].Text.ShouldBe(CertRules.Protected);
        outcome.Evidence.Columns["issuer"].Text.ShouldBe("Let's Encrypt");
    }

    [Theory]
    [InlineData(20, FindingSeverity.Medium, CertRules.Expiring)]
    [InlineData(5, FindingSeverity.High, CertRules.Expiring)]
    [InlineData(-3, FindingSeverity.Critical, CertRules.Expired)]
    public void CertPulse_ExpiryDecidesSeverityAndState(int daysLeft, FindingSeverity severity, string state)
    {
        var outcome = CertRules.Evaluate("www.example.com", Certificate(daysLeft), Now);

        outcome.Rule.Severity.ShouldBe(severity);
        outcome.Evidence.Facets!["certState"].ShouldBe([state]);
    }

    [Fact]
    public void CertPulse_TrustProblems()
    {
        var mismatch = CertRules.Evaluate("shop.example.com", Certificate(90, mismatch: true), Now);
        mismatch.Rule.Severity.ShouldBe(FindingSeverity.High);
        mismatch.Evidence.Facets!["certState"].ShouldBe([CertRules.Invalid]);
        mismatch.Evidence.Columns["ssl"].Text.ShouldBe(CertRules.NotProtected);

        CertRules.Evaluate("www.example.com", Certificate(90, selfSigned: true), Now).Rule.Severity.ShouldBe(FindingSeverity.High);

        var partial = CertRules.Evaluate("www.example.com", Certificate(90, partial: true), Now);
        partial.Rule.Severity.ShouldBe(FindingSeverity.Medium);
        partial.Evidence.Columns["ssl"].Text.ShouldBe(CertRules.Warning);

        CertRules.Evaluate("www.example.com", Certificate(90, protocol: "TLS 1.0"), Now).Rule.Severity.ShouldBe(FindingSeverity.Medium);
        CertRules.Evaluate("www.example.com", Certificate(90, keySize: 1024), Now).Rule.Note!.ShouldContain("1024");
    }

    [Fact]
    public void CertPulse_NoCertificate_IsInvalid()
    {
        var none = new TlsObservation(false, null, null, [], null, null, null, false, false, false, false, null, null, null, null);

        var outcome = CertRules.Evaluate("www.example.com", none, Now);

        outcome.Rule.Severity.ShouldBe(FindingSeverity.High);
        outcome.Evidence.Facets!["certState"].ShouldBe([CertRules.Invalid]);
        outcome.Evidence.Columns["expiration"].Text.ShouldBe("—");
    }

    [Fact]
    public void CertPulse_OnlyARefusedConnection_MeansNoHttps()
    {
        var refused = new SocketException((int)SocketError.ConnectionRefused);
        TlsInspector.IsRefused(refused).ShouldBeTrue();
        TlsInspector.IsRefused(new HttpRequestException("connect failed", refused)).ShouldBeTrue();

        // Slow or unreachable sites keep their last result.
        TlsInspector.IsRefused(new SocketException((int)SocketError.TimedOut)).ShouldBeFalse();
        TlsInspector.IsRefused(new SocketException((int)SocketError.HostUnreachable)).ShouldBeFalse();
        TlsInspector.IsRefused(new TaskCanceledException("timeout")).ShouldBeFalse();
        TlsInspector.IsRefused(new IOException("reset")).ShouldBeFalse();
    }
}