import { useState } from 'react'
import { Panel } from '../../components/ui/Panel'
import { ChartSkeleton } from '../../components/ui/Skeleton'
import { useWatchListSummary } from './api'
import type { WatchListSummary } from './api'
import { ChartUnavailable } from './insights/ChartUnavailable'
import { DiscoveryCombo } from './insights/DiscoveryCombo'
import { NeonBars } from './insights/NeonBars'
import type { NeonBar } from './insights/NeonBars'
import { SeverityRadial } from './insights/SeverityRadial'
import { TrendChart } from './insights/TrendChart'
import { useWatchListTrends } from './kpi/api'
import type { TrendDays, WatchListTrends } from './kpi/api'

/** Numbers behind the insight panels (pure, unit-tested). */
export function insightData(summary: WatchListSummary, trends: WatchListTrends | undefined) {
  const networks: NeonBar[] = summary.networks.map((n) => ({ name: n.name, value: n.count }))
  const countries: NeonBar[] = summary.countries.map((c) => ({ name: c.name, value: c.count }))
  const newInRange = trends?.newSubdomains.reduce((sum, n) => sum + n, 0) ?? 0
  const alertsChange =
    trends && trends.openAlerts.length > 1 ? trends.openAlerts.at(-1)! - trends.openAlerts[0]! : 0
  return { networks, countries, newInRange, alertsChange }
}

/**
 * Attack-surface insights for the chosen range: how the subdomain count grew (and what was found each day), open
 * alerts by severity with their trend, and where the public IPs are hosted. Every chart answers hover and focus.
 */
export function InsightPanels({ days }: { days: TrendDays }) {
  const { data: summary, isLoading } = useWatchListSummary()
  const { data: trends, error: trendsError } = useWatchListTrends(days)
  const [hosting, setHosting] = useState<'networks' | 'countries'>('networks')
  const facts = summary ? insightData(summary, trends) : undefined
  const loading = isLoading || !summary

  return (
    <section aria-label="Attack surface insights" className="mb-5 grid gap-4 xl:grid-cols-3">
      <Panel
        title={`Discovery (last ${days} days)`}
        subtitle={
          facts && summary
            ? `${summary.subdomains.toLocaleString('en-IN')} live subdomains · ${facts.newInRange.toLocaleString('en-IN')} new in ${days} days`
            : 'How your subdomains grew'
        }
      >
        {trendsError ? (
          <ChartUnavailable />
        ) : loading || !trends ? (
          <ChartSkeleton kind="line" />
        ) : (
          <div className="space-y-3">
            <DiscoveryCombo
              days={trends.days}
              totals={trends.subdomains}
              found={trends.newSubdomains}
            />
          </div>
        )}
      </Panel>

      <Panel
        title="Open alerts on watched assets"
        subtitle={
          facts && summary
            ? `${summary.openAlerts.total.toLocaleString('en-IN')} open · ${facts.alertsChange >= 0 ? '+' : '−'}${Math.abs(facts.alertsChange).toLocaleString('en-IN')} in ${days} days`
            : 'By severity and over time'
        }
      >
        {loading || !summary ? (
          <ChartSkeleton kind="donut" />
        ) : (
          <div className="space-y-4">
            <SeverityRadial alerts={summary.openAlerts} />
            {trends && (
              <TrendChart
                days={trends.days}
                label="Open alerts over time"
                series={[
                  { name: 'Open alerts', values: trends.openAlerts, color: 'var(--high)' },
                  {
                    name: 'Critical or high',
                    values: trends.urgentAlerts,
                    color: 'var(--critical)',
                  },
                ]}
              />
            )}
          </div>
        )}
      </Panel>

      <Panel
        title="Hosting"
        subtitle="Where your public IP addresses are hosted"
        actions={
          <div
            role="radiogroup"
            aria-label="Group hosting by"
            className="inline-flex rounded-lg border border-border p-0.5"
          >
            {(['networks', 'countries'] as const).map((k) => (
              <button
                key={k}
                type="button"
                role="radio"
                aria-checked={hosting === k}
                onClick={() => setHosting(k)}
                className={`rounded-md px-2.5 py-0.5 text-[11.5px] font-semibold capitalize ${hosting === k ? 'bg-primary text-primary-foreground' : 'text-muted-foreground hover:text-foreground'}`}
              >
                {k}
              </button>
            ))}
          </div>
        }
      >
        {loading || !facts ? (
          <ChartSkeleton kind="bar" />
        ) : (
          <NeonBars
            key={hosting}
            rows={hosting === 'networks' ? facts.networks : facts.countries}
            color={hosting === 'networks' ? 'var(--cyan)' : 'var(--violet)'}
            unit="IPs"
          />
        )}
      </Panel>
    </section>
  )
}
