namespace SolvoSky.Easm.Infrastructure.Modules.AssetScope.SubdomainMapper.Discovery;

/// <summary>
/// Common host labels (572) tried for every domain when <c>Scanning:CommonNames</c> is on. They find hosts that
/// no public source has seen (VPN, mail, UAT and admin hosts are often missing from certificate logs). They are
/// ordinary candidates: only names both resolvers prove are kept, and on a wildcard-DNS domain a name that only
/// this list suggested is dropped when it matches the wildcard (it would be the wildcard answering, not a host).
/// </summary>
internal static class CommonHostNames
{
    public const string Source = "common-names";

    public static readonly IReadOnlyList<string> Labels =
    [
        "www", "www1", "www2", "www3", "web", "web1", "web2", "mail", "mail1", "mail2", "mail3", "email", "webmail",
        "smtp", "smtp1", "smtp2", "pop", "pop3", "imap", "mx", "mx1", "mx2", "mx3", "exchange", "owa",
        "autodiscover", "autoconfig", "outlook", "mailgw", "mailgate", "relay", "ns", "ns1", "ns2", "ns3", "ns4",
        "dns", "dns1", "dns2", "vpn", "vpn1", "vpn2", "sslvpn", "remote", "ra", "access", "gateway", "gw",
        "firewall", "fw", "proxy", "citrix", "rdp", "rdweb", "vdi", "workspace", "sso", "idp", "adfs", "auth",
        "login", "signin", "oauth", "id", "identity", "accounts", "account", "portal", "portals", "my", "myaccount",
        "selfservice", "api", "api1", "api2", "apis", "api-dev", "api-uat", "api-test", "api-staging", "apigw",
        "apigateway", "gateway-api", "developer", "developers", "dev", "dev1", "dev2", "develop", "development",
        "devel", "test", "test1", "test2", "testing", "qa", "qa1", "qa2", "uat", "uat1", "uat2", "sit", "stage",
        "staging", "stg", "preprod", "pre-prod", "pre", "prod", "production", "live", "demo", "beta", "alpha",
        "sandbox", "sbx", "lab", "labs", "poc", "pilot", "training", "trial", "new", "old", "legacy", "backup",
        "bkp", "bk", "dr", "drsite", "admin", "administrator", "cpanel", "whm", "plesk", "panel", "controlpanel",
        "dashboard", "console", "manage", "management", "manager", "monitor", "monitoring", "status", "health",
        "grafana", "kibana", "prometheus", "nagios", "zabbix", "elk", "logs", "log", "syslog", "splunk", "jenkins",
        "ci", "cd", "build", "git", "gitlab", "github", "bitbucket", "svn", "repo", "nexus", "artifactory", "sonar",
        "sonarqube", "jira", "confluence", "wiki", "docs", "doc", "help", "support", "helpdesk", "servicedesk",
        "service", "services", "itsm", "ticket", "tickets", "crm", "erp", "sap", "hr", "hrms", "payroll", "finance",
        "billing", "pay", "payment", "payments", "invoice", "shop", "store", "ecommerce", "cart", "checkout",
        "order", "orders", "blog", "news", "media", "static", "assets", "cdn", "img", "images", "image", "files",
        "file", "upload", "uploads", "download", "downloads", "ftp", "sftp", "ftps", "share", "sharepoint",
        "intranet", "extranet", "internal", "corp", "corporate", "office", "office365", "o365", "teams", "meet",
        "video", "conference", "chat", "crm2", "learn", "lms", "elearning", "moodle", "careers", "jobs", "recruit",
        "hiring", "investor", "investors", "ir", "csr", "press", "about", "contact", "events", "event", "community",
        "forum", "forums", "m", "mobile", "app", "apps", "application", "ios", "android", "partner", "partners",
        "vendor", "vendors", "supplier", "suppliers", "b2b", "b2c", "customer", "customers", "client", "clients",
        "secure", "ssl", "cert", "certs", "pki", "ca", "crl", "ocsp", "time", "ntp", "ldap", "ad", "dc", "dc1",
        "dc2", "db", "db1", "db2", "database", "mysql", "sql", "mssql", "oracle", "postgres", "redis", "mongo",
        "elastic", "search", "solr", "cache", "memcache", "queue", "mq", "kafka", "rabbitmq", "storage", "s3", "nas",
        "san", "backup1", "vault", "secrets", "kms", "hsm", "iam", "cloud", "aws", "azure", "gcp", "k8s",
        "kubernetes", "docker", "registry", "rancher", "openshift", "cluster", "node", "node1", "node2", "host",
        "host1", "server", "server1", "server2", "srv", "srv1", "srv2", "app1", "app2", "apps1", "www-dev",
        "www-test", "www-uat", "www-stage", "beta1", "v1", "v2", "v3", "old-www", "newsite", "site", "sites",
        "web-dev", "webdev", "webtest", "webapp", "webapps", "webservice", "ws", "wss", "soap", "rest", "graphql",
        "gql", "socket", "push", "notify", "notification", "sms", "otp", "mfa", "2fa", "voice", "sip", "voip", "pbx",
        "asterisk", "lync", "skype", "meet1", "zoom", "webex", "calendar", "cal", "contacts", "directory", "phone",
        "tel", "fax", "print", "printer", "scan", "scanner", "cams", "cam", "camera", "cctv", "nvr", "iot", "scada",
        "ot", "plc", "mes", "wms", "tms", "pos", "kiosk", "atm", "netbanking", "ebanking", "ibanking", "banking",
        "onlinebanking", "retail", "corporatebanking", "mbanking", "upi", "cards", "card", "loans", "loan",
        "insurance", "invest", "trade", "trading", "markets", "research", "reports", "report", "analytics", "stats",
        "statistics", "data", "bi", "tableau", "powerbi", "metabase", "superset", "etl", "warehouse", "dwh",
        "hadoop", "spark", "airflow", "ml", "ai", "chatbot", "bot", "assistant", "translate", "maps", "map", "geo",
        "location", "track", "tracking", "logistics", "shipping", "delivery", "fleet", "transport", "energy",
        "power", "solar", "grid", "plant", "plants", "port", "ports", "airport", "airports", "gas", "oil", "infra",
        "infrastructure", "network", "net", "lan", "wan", "wifi", "guest", "radius", "nac", "mdm", "intune",
        "airwatch", "avs", "av", "antivirus", "edr", "soc", "siem", "waf", "ids", "ips", "honeypot", "security",
        "sec", "infosec", "pentest", "bugbounty", "abuse", "noc", "ops", "devops", "sre", "it", "itdept", "infra1",
        "mgmt", "oob", "ilo", "idrac", "ipmi", "bmc", "kvm", "console1", "vcenter", "esxi", "vsphere", "hyperv",
        "proxmox", "xen", "citrix1", "storefront", "netscaler", "f5", "lb", "lb1", "lb2", "haproxy", "nginx",
        "apache", "iis", "tomcat", "jboss", "weblogic", "websphere", "origin", "origin-www", "edge", "cache1",
        "cdn1", "cdn2", "akamai", "cloudfront", "s1", "s2", "s3a", "e1", "e2", "hk", "sg", "uk", "us", "eu", "in",
        "india", "asia", "emea", "apac", "na", "global", "intl", "en", "hi"
    ];
}
