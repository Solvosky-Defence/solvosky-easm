import { Download } from 'lucide-react'
import { ErrorState } from '../../components/feedback/States'
import { Button } from '../../components/ui/Button'
import { Panel } from '../../components/ui/Panel'
import { ActivityTrend } from '../../features/dashboard/ActivityTrend'
import { InsightsSection } from '../../features/dashboard/InsightsSection'
import { ModulePostureCard } from '../../features/dashboard/ModulePostureCard'
import { OverviewSkeleton } from '../../features/dashboard/OverviewSkeleton'
import { useOverview } from '../../features/dashboard/overview-api'
import { PostureGauge } from '../../features/dashboard/PostureGauge'
import { timeAgo } from '../../features/dashboard/severity'
import { SeverityOverview } from '../../features/dashboard/SeverityOverview'
import { ThreatMap } from '../../features/dashboard/ThreatMap'
import { TopRisks } from '../../features/dashboard/TopRisks'
import { useMe } from '../../features/workspace/api'
import { PageHeader } from '../PageHeader'

/**
 * Workspace overview: the organisation's security rating, open findings by severity, 30-day activity, the most
 * serious findings, where its servers are, and each module's state – all from its own scan results.
 */
export function DashboardPage() {
  const { data: overview, isPending, error, refetch } = useOverview()
  const { data: me } = useMe()
  const organization = me?.organization
  const lastScan = overview?.lastScanAt
    ? `last scan ${timeAgo(overview.lastScanAt)}`
    : 'last scan: not yet run'
  const scannedModules = overview?.modules.filter((m) => m.rating).length ?? 0

  return (
    <>
      <PageHeader
        title={organization ? `${organization.name} — Security Posture` : 'Security Posture'}
        description={[organization?.rootDomain, overview ? lastScan : null]
          .filter(Boolean)
          .join(' · ')}
        actions={
          <Button variant="outline" size="sm" disabled title="Reports arrive in Phase H">
            <Download className="size-4" aria-hidden="true" />
            Export Report
          </Button>
        }
      />

      {error && <ErrorState error={error} onRetry={() => void refetch()} />}
      {isPending && <OverviewSkeleton />}

      {overview && (
        <>
          <div className="grid gap-4 xl:grid-cols-[320px_minmax(0,1fr)]">
            <Panel title="Security Posture" subtitle="Overall rating (0–100)">
              <PostureGauge
                rating={overview.rating}
                openTotal={overview.open.total}
                scannedModules={scannedModules}
              />
            </Panel>
            <Panel title="Security Overview" subtitle="Open findings by severity">
              <SeverityOverview overview={overview} />
            </Panel>
          </div>

          <div className="mt-4 grid gap-4 xl:grid-cols-[minmax(0,1fr)_380px]">
            <Panel
              title="Open findings trend"
              subtitle="Open findings by severity over the last 30 days"
            >
              <ActivityTrend trend={overview.trend} />
            </Panel>
            <Panel title="Top risks" subtitle="Most serious open findings">
              <TopRisks risks={overview.topRisks} modules={overview.modules} />
            </Panel>
          </div>
        </>
      )}

      {overview && overview.modules.length > 0 && (
        <section aria-labelledby="modules-heading" className="mt-6">
          <h2 id="modules-heading" className="mb-3 text-sm font-semibold">
            Security modules
          </h2>
          <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-3">
            {overview.modules.map((module) => (
              <ModulePostureCard key={module.code} module={module} />
            ))}
          </div>
        </section>
      )}

      <div className="mt-6">
        <ThreatMap />
      </div>

      <div className="mt-6">
        <InsightsSection />
      </div>
    </>
  )
}
