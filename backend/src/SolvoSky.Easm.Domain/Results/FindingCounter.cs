namespace SolvoSky.Easm.Domain.Results;

/// <summary>
/// Last Alert ID number used by one organisation in one sub-module, so every customer's Alert IDs run 0001, 0002 …
/// without gaps and reveal nothing about other organisations. Incremented atomically in the database
/// (INSERT … ON CONFLICT DO UPDATE … RETURNING) when a finding is created; never decremented.
/// </summary>
public sealed class FindingCounter
{
    public const int SubModuleCodeMaxLength = 50;

    private FindingCounter()
    {
    }

    public Guid OrganizationId { get; private set; }

    public string SubModuleCode { get; private set; } = string.Empty;

    public long LastValue { get; private set; }
}
