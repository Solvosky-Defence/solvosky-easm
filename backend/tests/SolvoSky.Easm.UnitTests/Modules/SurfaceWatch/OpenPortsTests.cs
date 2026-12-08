using System.Net;
using System.Text;

using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Modules.SurfaceWatch.OpenPorts;
using SolvoSky.Easm.Infrastructure.Scanning;

namespace SolvoSky.Easm.UnitTests.Modules.SurfaceWatch;

/// <summary>SurfaceWatch › Open Ports: port catalog, service identification, rules and CDN edge detection.</summary>
public sealed class OpenPortsTests
{
    [Fact]
    public void Catalog_has_unique_valid_tcp_ports()
    {
        PortCatalog.Ports.Select(p => p.Port).Distinct().Count().ShouldBe(PortCatalog.Ports.Count);
        PortCatalog.Ports.ShouldAllBe(p => p.Port > 0 && p.Port < 65536 && p.Service.Length > 0 && p.Impact.Length > 0);
        PortCatalog.Info(6379).Risk.ShouldBe(FindingSeverity.Critical);
        PortCatalog.Info(3389).Risk.ShouldBe(FindingSeverity.High);
        PortCatalog.Info(443).Risk.ShouldBe(FindingSeverity.Low);
        PortCatalog.Info(443).Common.ShouldBeTrue();
        PortCatalog.Info(1).Service.ShouldBe("Unknown");
    }

    [Theory]
    [InlineData(22, "SSH-2.0-OpenSSH_9.6\r\n", "SSH")]
    [InlineData(5900, "RFB 003.008\n", "VNC")]
    [InlineData(110, "+OK POP3 ready\r\n", "POP3")]
    [InlineData(143, "* OK IMAP4rev1 ready\r\n", "IMAP")]
    [InlineData(25, "220 mail.example.com ESMTP\r\n", "SMTP")]
    [InlineData(21, "220 ProFTPD Server\r\n", "FTP")]
    public void Identify_reads_the_service_greeting(int port, string greeting, string service)
    {
        var (found, banner) = PortProbe.Identify(port, Encoding.ASCII.GetBytes(greeting));
        found.ShouldBe(service);
        banner.ShouldNotBeNull();
        banner.ShouldNotContain("\r");
    }

    [Fact]
    public void Identify_reads_a_mysql_handshake_and_ignores_silence()
    {
        byte[] handshake = [0x4a, 0, 0, 0, 0x0A, .. Encoding.ASCII.GetBytes("8.0.36"), 0, 1, 2, 3];
        PortProbe.Identify(3306, handshake).Service.ShouldBe("MySQL");
        PortProbe.Identify(3306, handshake).Banner.ShouldBe("MySQL 8.0.36");
        PortProbe.Identify(8080, []).ShouldBe((null, null));
    }

    [Fact]
    public void Rules_give_one_keyed_finding_per_port_with_host_names()
    {
        var outcome = OpenPortsRules.Evaluate("203.0.113.10", new PortResult(6379, true, null, null), ["api.example.com", "example.com"]);

        outcome.Key.ShouldBe("tcp/6379");
        outcome.Rule.Severity.ShouldBe(FindingSeverity.Critical);
        outcome.Evidence.Columns["asset"].Text.ShouldBe("203.0.113.10");
        outcome.Evidence.Columns["port"].Text.ShouldBe("6379");
        outcome.Evidence.Columns["protocol"].Text.ShouldBe("TCP");
        outcome.Evidence.Columns["hosts"].Items.ShouldBe(["api.example.com", "example.com"]);
        outcome.Evidence.Facets!["identified"].ShouldBe([OpenPortsRules.ByPort]);
        outcome.Evidence.Facets["serviceClass"].ShouldBe(["Other"]);
    }

    [Fact]
    public void Rules_use_the_verified_service_and_show_a_dash_without_host_names()
    {
        var outcome = OpenPortsRules.Evaluate("203.0.113.10", new PortResult(2222, true, "SSH", "SSH-2.0-OpenSSH_9.6"), []);

        outcome.Evidence.Columns["service"].Text.ShouldBe("SSH");
        outcome.Evidence.Columns["hosts"].Text.ShouldBe("—");
        outcome.Evidence.Columns["hosts"].Items.ShouldBeNull();
        outcome.Evidence.Facets!["identified"].ShouldBe([OpenPortsRules.Verified]);
    }

    [Fact]
    public void Rules_keep_every_host_name_and_the_other_open_ports_for_the_expanded_row()
    {
        var hosts = Enumerable.Range(1, 25).Select(i => $"h{i}.example.com").ToList();
        PortResult[] open = [new(22, true, "SSH", null), new(3306, true, null, null)];

        var detail = OpenPortsRules.Evaluate("203.0.113.10", open[1], hosts, open).Evidence.Detail;

        detail.Hosts.Count.ShouldBe(25);
        detail.TotalHosts.ShouldBe(25);
        detail.Port.ShouldBe(3306);
        detail.Risk.ShouldBe("Critical");
        detail.OpenPorts.Select(p => p.Port).ShouldBe([22, 3306]);
        detail.OpenPorts[0].Service.ShouldBe("SSH");
    }

    [Theory]
    [InlineData("Cloudflare, Inc.", true)]
    [InlineData("Akamai International B.V.", true)]
    [InlineData("Hetzner Online GmbH", false)]
    [InlineData(null, false)]
    public void Edge_networks_are_recognised(string? network, bool edge) => EdgeNetworks.IsEdgeNetwork(network).ShouldBe(edge);

    [Fact]
    public void Open_ports_is_a_surfacewatch_sub_module_that_accepts_ip_identifiers()
    {
        ScanModules.SubModulesOf(ScanModules.SurfaceWatch).ShouldContain(ScanModules.OpenPorts);
        ScanModules.ReferencePrefix(ScanModules.OpenPorts).ShouldBe("SW-OP");
        ScanModules.IdentifierTypes[ScanModules.SurfaceWatch].ShouldContain(ScanModules.IpAddressType);
    }

    [Theory]
    [InlineData("104.16.1.1", true)]
    [InlineData("172.67.1.1", true)]
    [InlineData("162.159.200.1", true)]
    [InlineData("2606:4700::1", true)]
    [InlineData("::ffff:104.16.1.1", true)]
    [InlineData("8.8.8.8", false)]
    [InlineData("103.149.127.149", false)]
    [InlineData("2001:4860:4860::8888", false)]
    public void Cloudflare_addresses_are_edge_addresses(string address, bool edge) =>
        EdgeNetworks.IsEdgeAddress(IPAddress.Parse(address)).ShouldBe(edge);

    [Fact]
    public void Unknown_address_is_not_an_edge_address() => EdgeNetworks.IsEdgeAddress(null).ShouldBeFalse();

    [Theory]
    [InlineData(0, false)]
    [InlineData(24, false)]
    [InlineData(25, true)]
    [InlineData(40, true)]
    public void Addresses_answering_on_every_port_are_skipped(int openPorts, bool skipped) =>
        OpenPortsRules.AnswersOnEveryPort(openPorts).ShouldBe(skipped);
}