using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Workspace;

namespace SolvoSky.Easm.Application.Dashboard;

/// <summary><c>GET /dashboard/overview</c>: the current organisation's overview page (its own data only, subscribed modules only).</summary>
public sealed class GetOverviewHandler(WorkspaceContext context, ModuleAccess moduleAccess, IDashboardQueries queries, IClock clock)
{
    public async Task<OverviewDto> HandleAsync(CancellationToken cancellationToken)
    {
        _ = context.RequireOrganizationId();
        var modules = await moduleAccess.GetAllowedModulesAsync(cancellationToken);
        var now = clock.UtcNow;
        var data = await queries.OverviewDataAsync(now.AddDays(-OverviewBuilder.TrendDays), OverviewBuilder.MaxTopRisks * 4, cancellationToken);
        return OverviewBuilder.Build(modules, data, now);
    }
}