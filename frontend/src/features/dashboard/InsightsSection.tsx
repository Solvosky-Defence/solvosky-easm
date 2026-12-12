import { ErrorState } from '../../components/feedback/States'
import { Panel } from '../../components/ui/Panel'
import { ExpiringSoon } from './ExpiringSoon'
import { ExposedAssets } from './ExposedAssets'
import { FindingsAge } from './FindingsAge'
import { InsightsSkeleton } from './InsightsSkeleton'
import { useInsights } from './insights-api'
import { RecentChanges } from './RecentChanges'
import { WidgetBoundary } from './WidgetBoundary'

/**
 * The lower half of the overview, answering a security team's morning questions: what must be renewed, which hosts
 * to fix first, what changed this week, and how long findings have been waiting.
 */
export function InsightsSection() {
  const { data, isPending, error, refetch } = useInsights()

  if (error) return <ErrorState error={error} onRetry={() => void refetch()} />
  if (isPending) return <InsightsSkeleton />

  return (
    <section aria-label="Insights" className="space-y-4">
      <div className="grid gap-4 xl:grid-cols-2">
        <Panel title="Expiring soon" subtitle="Certificates within 30 days, domains within 60 days">
          <WidgetBoundary name="Expiring soon">
            <ExpiringSoon items={data.expiring ?? []} />
          </WidgetBoundary>
        </Panel>
        <Panel title="Most exposed assets" subtitle="Hosts with the most serious open findings">
          <WidgetBoundary name="Most exposed assets">
            <ExposedAssets assets={data.exposedAssets ?? []} />
          </WidgetBoundary>
        </Panel>
      </div>
      <div className="grid gap-4 xl:grid-cols-[minmax(0,1fr)_360px]">
        <Panel title="Recent changes" subtitle="Found and fixed in the last 7 days">
          <WidgetBoundary name="Recent changes">
            <RecentChanges days={data.changeDays ?? []} changes={data.changes ?? []} />
          </WidgetBoundary>
        </Panel>
        <Panel title="Findings age" subtitle="How long open findings have waited">
          <WidgetBoundary name="Findings age">
            <FindingsAge bands={data.age ?? []} oldest={data.oldest ?? []} />
          </WidgetBoundary>
        </Panel>
      </div>
    </section>
  )
}
