using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Workspace;

namespace SolvoSky.Easm.Application.Dashboard;

/// <summary><c>GET /dashboard/insights</c>: renewals due, recent changes, most exposed hosts and findings age (own data, subscribed modules only).</summary>
public sealed class GetInsightsHandler(WorkspaceContext context, ModuleAccess moduleAccess, IDashboardQueries queries, IClock clock)
{
    public async Task<InsightsDto> HandleAsync(CancellationToken cancellationToken)
    {
        _ = context.RequireOrganizationId();
        var modules = await moduleAccess.GetAllowedModulesAsync(cancellationToken);
        var now = clock.UtcNow;
        var data = await queries.InsightsDataAsync(
            now.AddDays(InsightsBuilder.DomainWindowDays + 1),
            now.AddDays(-InsightsBuilder.CertificateWindowDays - 1),
            now.AddDays(-InsightsBuilder.ChangeDays),
            cancellationToken);
        return InsightsBuilder.Build(modules, data, now);
    }
}