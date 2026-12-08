using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using SolvoSky.Easm.Infrastructure.Scanning;

namespace SolvoSky.Easm.Infrastructure.Modules.SurfaceWatch.CertPulse;

/// <summary>What one TLS handshake with a site showed. All text is cleaned; nothing from the server is trusted.</summary>
internal sealed record TlsObservation(
    bool HandshakeCompleted,
    string? Protocol,
    string? Subject,
    IReadOnlyList<string> DnsNames,
    string? Issuer,
    DateTimeOffset? NotBefore,
    DateTimeOffset? NotAfter,
    bool NameMismatch,
    bool SelfSigned,
    bool UntrustedRoot,
    bool IncompleteChain,
    string? KeyAlgorithm,
    int? KeySize,
    string? SignatureAlgorithm,
    string? Thumbprint)
{
    public bool HasCertificate => NotAfter is not null;
}

/// <summary>One TLS check: what the handshake showed, or – when no connection was made – whether port 443 is closed.</summary>
/// <param name="Closed">
/// The connection was refused: nothing listens on port 443, so the site has no HTTPS now. A timeout or an unreachable
/// address is NOT closed – the site may be slow or briefly down, and its last result must stay.
/// </param>
internal sealed record TlsProbe(TlsObservation? Observation, bool Closed)
{
    public static TlsProbe Of(TlsObservation observation) => new(observation, false);
}

/// <summary>
/// Reads the certificate a site presents on port 443: TCP to the addresses both resolvers proved (public only, through
/// <see cref="OutboundSafety"/>), a TLS handshake with the host name (SNI), then the connection is closed – no HTTP
/// request, no data. The certificate is only observed: the chain is built from the local trust store with
/// certificate downloads and revocation lookups switched OFF, so the scanner never fetches URLs taken from a
/// certificate (an intermediate the server does not send is reported as an incomplete chain).
/// </summary>
internal static class TlsInspector
{
    private const int HttpsPort = 443;
    private const int MaxDnsNames = 50;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    /// <summary>The observation, or why there is none (port 443 refused, or no answer in time).</summary>
    public static async Task<TlsProbe> InspectAsync(string host, IReadOnlyList<IPAddress> addresses, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        ArgumentNullException.ThrowIfNull(addresses);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);

        Stream stream;
        try
        {
            stream = await OutboundSafety.ConnectPublicAsync(new DnsEndPoint(host, HttpsPort), [HttpsPort], addresses, timeout.Token).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is HttpRequestException or SocketException or IOException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return new TlsProbe(null, IsRefused(exception));
        }

        var errors = SslPolicyErrors.None;
        var chainFlags = X509ChainStatusFlags.NoError;
        X509Certificate2? certificate = null;
        try
        {
            await using (stream.ConfigureAwait(false))
            {
                using var tls = new SslStream(stream, leaveInnerStreamOpen: false);
                var options = new SslClientAuthenticationOptions
                {
                    TargetHost = host,
                    CertificateRevocationCheckMode = X509RevocationMode.NoCheck,
                    CertificateChainPolicy = new X509ChainPolicy
                    {
                        RevocationMode = X509RevocationMode.NoCheck,
                        DisableCertificateDownloads = true,
                    },

                    // Observe only: the connection is closed right after the handshake, nothing is sent over it.
                    RemoteCertificateValidationCallback = (_, cert, chain, policyErrors) =>
                    {
                        errors = policyErrors;
                        if (chain is not null)
                        {
                            foreach (var status in chain.ChainStatus)
                            {
                                chainFlags |= status.Status;
                            }
                        }

                        certificate?.Dispose();
                        certificate = cert is null ? null : X509CertificateLoader.LoadCertificate(cert.GetRawCertData());
                        return true;
                    },
                };

                try
                {
                    await tls.AuthenticateAsClientAsync(options, timeout.Token).ConfigureAwait(false);
                }
                catch (Exception exception) when (exception is AuthenticationException or IOException
                    || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
                {
                    return TlsProbe.Of(Observe(certificate, false, null, errors, chainFlags));
                }

                return TlsProbe.Of(Observe(certificate, true, Protocol(tls.SslProtocol), errors, chainFlags));
            }
        }
        finally
        {
            certificate?.Dispose();
        }
    }

    /// <summary>True when the connection was actively refused (somewhere in the exception chain).</summary>
    internal static bool IsRefused(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is SocketException { SocketErrorCode: SocketError.ConnectionRefused })
            {
                return true;
            }
        }

        return false;
    }

    private static TlsObservation Observe(X509Certificate2? certificate, bool completed, string? protocol, SslPolicyErrors errors, X509ChainStatusFlags flags)
    {
        if (certificate is null)
        {
            return new TlsObservation(completed, protocol, null, [], null, null, null, false, false, false, false, null, null, null, null);
        }

        var selfSigned = certificate.SubjectName.RawData.AsSpan().SequenceEqual(certificate.IssuerName.RawData);
        var (algorithm, size) = Key(certificate);
        return new TlsObservation(
            completed,
            protocol,
            OutboundSafety.CleanText(certificate.GetNameInfo(X509NameType.SimpleName, forIssuer: false), 200),
            DnsNames(certificate),
            Issuer(certificate),
            new DateTimeOffset(certificate.NotBefore.ToUniversalTime()),
            new DateTimeOffset(certificate.NotAfter.ToUniversalTime()),
            errors.HasFlag(SslPolicyErrors.RemoteCertificateNameMismatch),
            selfSigned,
            !selfSigned && flags.HasFlag(X509ChainStatusFlags.UntrustedRoot),
            flags.HasFlag(X509ChainStatusFlags.PartialChain),
            algorithm,
            size,
            OutboundSafety.CleanText(certificate.SignatureAlgorithm.FriendlyName, 40),
            Convert.ToHexString(certificate.GetCertHash(HashAlgorithmName.SHA256)));
    }

    /// <summary>Issuer organisation (O=), else its common name.</summary>
    private static string? Issuer(X509Certificate2 certificate)
    {
        string? organisation = null;
        foreach (var part in certificate.IssuerName.EnumerateRelativeDistinguishedNames())
        {
            if (part.GetSingleElementType().Value == "2.5.4.10")
            {
                organisation = part.GetSingleElementValue();
            }
        }

        return OutboundSafety.CleanText(organisation ?? certificate.GetNameInfo(X509NameType.SimpleName, forIssuer: true), 100);
    }

    private static IReadOnlyList<string> DnsNames(X509Certificate2 certificate)
    {
        var names = new List<string>();
        foreach (var extension in certificate.Extensions)
        {
            if (extension is X509SubjectAlternativeNameExtension san)
            {
                foreach (var name in san.EnumerateDnsNames().Take(MaxDnsNames))
                {
                    if (OutboundSafety.CleanText(name, 253) is { } clean)
                    {
                        names.Add(clean.ToLowerInvariant());
                    }
                }
            }
        }

        return names;
    }

    private static (string? Algorithm, int? Size) Key(X509Certificate2 certificate)
    {
        using var rsa = certificate.GetRSAPublicKey();
        if (rsa is not null)
        {
            return ("RSA", rsa.KeySize);
        }

        using var ecdsa = certificate.GetECDsaPublicKey();
        return ecdsa is not null ? ("ECDSA", ecdsa.KeySize) : (OutboundSafety.CleanText(certificate.PublicKey.Oid.FriendlyName, 40), null);
    }

#pragma warning disable SYSLIB0039 // TLS 1.0 / 1.1 are named only to report them, never enabled by us.
    private static string Protocol(SslProtocols protocol) => protocol switch
    {
        SslProtocols.Tls13 => "TLS 1.3",
        SslProtocols.Tls12 => "TLS 1.2",
        SslProtocols.Tls11 => "TLS 1.1",
        SslProtocols.Tls => "TLS 1.0",
        _ => "Unknown",
    };
#pragma warning restore SYSLIB0039
}