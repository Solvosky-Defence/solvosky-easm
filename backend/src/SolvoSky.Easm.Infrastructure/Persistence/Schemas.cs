namespace SolvoSky.Easm.Infrastructure.Persistence;

/// <summary>One PostgreSQL schema per area of the modular monolith (docs/foundation/12).</summary>
internal static class Schemas
{
    public const string Catalog = "catalog";
    public const string Identity = "identity";
    public const string Tenancy = "tenancy";
    public const string Scope = "scope";
    public const string Scanning = "scanning";
    public const string Results = "results";
    public const string Operations = "operations";
    public const string Audit = "audit";
    public const string Notifications = "notifications";
}