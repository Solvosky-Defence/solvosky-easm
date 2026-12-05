using SolvoSky.Easm.Domain.Results;

namespace SolvoSky.Easm.Infrastructure.Modules.SurfaceWatch.OpenPorts;

/// <summary>A TCP port the scanner checks: the service normally behind it and the risk when it is open to the internet.</summary>
internal sealed record PortInfo(int Port, string Service, FindingSeverity Risk, string Impact, bool Common = false);

/// <summary>
/// The ports Open Ports checks: the services attackers look for first (remote access, databases, caches, admin
/// panels, container and cluster APIs, file sharing, message brokers) plus web and mail ports, over TCP. A curated
/// list, not all 65,535: every port is one connection to the customer's server, so the list is kept to what matters. Risk is for
/// the service being reachable from the whole internet.
/// </summary>
internal static class PortCatalog
{
    private const string RemoteAccess = "Remote login exposed to the internet is brute-forced constantly and is a common way in.";
    private const string Database = "A database must never be reachable from the internet; weak or missing passwords mean data theft or ransom.";
    private const string NoAuthCache = "This service often has no authentication: anyone can read or change its data, or use it to attack others.";
    private const string AdminPanel = "An administration panel exposed to the internet invites password guessing and exploitation.";
    private const string ClusterApi = "A container or cluster API exposed to the internet can give full control of the servers.";
    private const string FileShare = "File sharing exposed to the internet leaks data and is a frequent target of worms and ransomware.";
    private const string Broker = "A message broker exposed to the internet can leak or accept messages from anyone.";
    private const string Plaintext = "The protocol sends passwords and data unencrypted.";
    private const string WebAlt = "A web service on a non-standard port is often a forgotten test, admin or backend site.";
    private const string Web = "Standard web port.";
    private const string Mail = "Standard mail port; make sure it only accepts encrypted, authenticated logins.";

    public static readonly IReadOnlyList<PortInfo> Ports =
    [
        // Remote access
        new(22, "SSH", FindingSeverity.Medium, "SSH open to the internet is brute-forced constantly; allow key-based logins only, ideally from known addresses.", Common: true),
        new(23, "Telnet", FindingSeverity.Critical, "Telnet sends logins in clear text and is a favourite of botnets."),
        new(3389, "RDP", FindingSeverity.High, RemoteAccess),
        new(5900, "VNC", FindingSeverity.Critical, RemoteAccess),
        new(5901, "VNC", FindingSeverity.Critical, RemoteAccess),
        new(5985, "WinRM", FindingSeverity.High, RemoteAccess),
        new(5986, "WinRM-HTTPS", FindingSeverity.High, RemoteAccess),
        new(2222, "SSH-Alt", FindingSeverity.Medium, RemoteAccess),

        // File transfer and sharing
        new(21, "FTP", FindingSeverity.High, "FTP sends logins in clear text; anonymous FTP often leaks files."),
        new(111, "RPCbind", FindingSeverity.High, FileShare),
        new(135, "MSRPC", FindingSeverity.High, FileShare),
        new(139, "NetBIOS", FindingSeverity.High, FileShare),
        new(445, "SMB", FindingSeverity.Critical, FileShare),
        new(873, "rsync", FindingSeverity.High, FileShare),
        new(2049, "NFS", FindingSeverity.High, FileShare),

        // Databases
        new(1433, "MSSQL", FindingSeverity.Critical, Database),
        new(1521, "Oracle DB", FindingSeverity.Critical, Database),
        new(3306, "MySQL", FindingSeverity.Critical, Database),
        new(5432, "PostgreSQL", FindingSeverity.Critical, Database),
        new(5984, "CouchDB", FindingSeverity.Critical, Database),
        new(7474, "Neo4j", FindingSeverity.Critical, Database),
        new(8086, "InfluxDB", FindingSeverity.Critical, Database),
        new(9042, "Cassandra", FindingSeverity.Critical, Database),
        new(27017, "MongoDB", FindingSeverity.Critical, Database),
        new(27018, "MongoDB", FindingSeverity.Critical, Database),
        new(28017, "MongoDB HTTP", FindingSeverity.Critical, Database),
        new(50000, "DB2", FindingSeverity.Critical, Database),

        // Caches and search engines (often no authentication)
        new(6379, "Redis", FindingSeverity.Critical, NoAuthCache),
        new(11211, "Memcached", FindingSeverity.Critical, NoAuthCache),
        new(9200, "Elasticsearch", FindingSeverity.Critical, NoAuthCache),
        new(9300, "Elasticsearch", FindingSeverity.Critical, NoAuthCache),
        new(8983, "Solr", FindingSeverity.High, NoAuthCache),

        // Containers, clusters, service discovery
        new(2375, "Docker API", FindingSeverity.Critical, ClusterApi),
        new(2376, "Docker API (TLS)", FindingSeverity.High, ClusterApi),
        new(2379, "etcd", FindingSeverity.Critical, ClusterApi),
        new(6443, "Kubernetes API", FindingSeverity.High, ClusterApi),
        new(10250, "Kubelet", FindingSeverity.Critical, ClusterApi),
        new(8500, "Consul", FindingSeverity.High, ClusterApi),
        new(2181, "ZooKeeper", FindingSeverity.High, ClusterApi),

        // Message brokers
        new(1883, "MQTT", FindingSeverity.High, Broker),
        new(5672, "AMQP", FindingSeverity.High, Broker),
        new(9092, "Kafka", FindingSeverity.High, Broker),
        new(15672, "RabbitMQ admin", FindingSeverity.High, AdminPanel),
        new(61616, "ActiveMQ", FindingSeverity.High, Broker),

        // Administration panels and application servers
        new(2082, "cPanel", FindingSeverity.High, AdminPanel),
        new(2083, "cPanel (TLS)", FindingSeverity.High, AdminPanel),
        new(2086, "WHM", FindingSeverity.High, AdminPanel),
        new(2087, "WHM (TLS)", FindingSeverity.High, AdminPanel),
        new(8009, "AJP", FindingSeverity.High, "Apache JServ (AJP) exposed to the internet allows file reads on many Tomcat versions (Ghostcat)."),
        new(7001, "WebLogic", FindingSeverity.High, AdminPanel),
        new(9990, "WildFly admin", FindingSeverity.High, AdminPanel),
        new(10000, "Webmin", FindingSeverity.High, AdminPanel),
        new(8291, "MikroTik Winbox", FindingSeverity.High, AdminPanel),
        new(9090, "Admin console", FindingSeverity.Medium, AdminPanel),
        new(5601, "Kibana", FindingSeverity.High, AdminPanel),
        new(3000, "Web app / Grafana", FindingSeverity.Medium, WebAlt),
        new(9100, "Printer / node exporter", FindingSeverity.Medium, WebAlt),

        // Web
        new(80, "HTTP", FindingSeverity.Medium, "Plain HTTP: pages and logins can be read or changed in transit unless every request is redirected to HTTPS.", Common: true),
        new(443, "HTTPS", FindingSeverity.Low, Web, Common: true),
        new(8000, "HTTP-Alt", FindingSeverity.Medium, WebAlt),
        new(8008, "HTTP-Alt", FindingSeverity.Medium, WebAlt),
        new(8080, "HTTP-Proxy", FindingSeverity.Medium, WebAlt),
        new(8081, "HTTP-Alt", FindingSeverity.Medium, WebAlt),
        new(8088, "HTTP-Alt", FindingSeverity.Medium, WebAlt),
        new(8443, "HTTPS-Alt", FindingSeverity.Medium, WebAlt),
        new(8888, "HTTP-Alt", FindingSeverity.Medium, WebAlt),
        new(9443, "HTTPS-Alt", FindingSeverity.Medium, WebAlt),
        new(5000, "HTTP-Alt", FindingSeverity.Medium, WebAlt),
        new(4443, "HTTPS-Alt", FindingSeverity.Medium, WebAlt),

        // Mail and DNS
        new(25, "SMTP", FindingSeverity.Low, Mail, Common: true),
        new(465, "SMTPS", FindingSeverity.Low, Mail, Common: true),
        new(587, "Submission", FindingSeverity.Low, Mail, Common: true),
        new(110, "POP3", FindingSeverity.Medium, Plaintext),
        new(143, "IMAP", FindingSeverity.Medium, Plaintext),
        new(993, "IMAPS", FindingSeverity.Low, Mail, Common: true),
        new(995, "POP3S", FindingSeverity.Low, Mail, Common: true),
        new(53, "DNS", FindingSeverity.Low, "DNS over TCP; expected on name servers only.", Common: true),

        // Network and VPN services
        new(1723, "PPTP VPN", FindingSeverity.High, "PPTP is a broken VPN protocol; its encryption can be cracked."),
        new(1194, "OpenVPN", FindingSeverity.Low, "VPN endpoint; keep it patched and protected with strong authentication."),
        new(3128, "Squid proxy", FindingSeverity.High, "An open proxy lets anyone relay traffic through your address."),
        new(1080, "SOCKS proxy", FindingSeverity.High, "An open proxy lets anyone relay traffic through your address."),
        new(5060, "SIP", FindingSeverity.Medium, "SIP telephony exposed to the internet is abused for toll fraud."),
        new(389, "LDAP", FindingSeverity.High, "A directory service exposed to the internet leaks users and invites password guessing."),
        new(636, "LDAPS", FindingSeverity.High, "A directory service exposed to the internet leaks users and invites password guessing."),
        new(88, "Kerberos", FindingSeverity.High, "A domain controller service exposed to the internet."),
    ];

    private static readonly Dictionary<int, PortInfo> ByPort = Ports.ToDictionary(p => p.Port);

    public static PortInfo Info(int port) => ByPort.TryGetValue(port, out var info)
        ? info
        : new PortInfo(port, "Unknown", FindingSeverity.Medium, "An unidentified service is reachable from the internet; check what runs there.");
}