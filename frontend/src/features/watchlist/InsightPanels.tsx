import { BarChart, DonutChart, LineChart } from '../../components/charts/Charts'
import type { ChartDatum } from '../../components/charts/Charts'
import { Panel } from '../../components/ui/Panel'
import { ChartSkeleton } from '../../components/ui/Skeleton'
import { useWatchListSummary } from './api'
import type { WatchListSummary } from './api'

/** Chart data from the summary (pure, unit-tested). Severity names match the chart's colour keys. */
export function insightData(summary: WatchListSummary) {
  const discovery: ChartDatum[] = summary.discovery.map((p) => ({
    name: p.date,
    value: p.subdomains,
  }))
  const alerts: ChartDatum[] = [
    { name: 'critical', value: summary.openAlerts.critical },
    { name: 'high', value: summary.openAlerts.high },
    { name: 'medium', value: summary.openAlerts.medium },
    { name: 'low', value: summary.openAlerts.low },
  ]
  const networks: ChartDatum[] = summary.networks.map((n) => ({ name: n.name, value: n.count }))
  const newThisMonth = summary.discovery.reduce((sum, p) => sum + p.subdomains, 0)
  return { discovery, alerts, networks, newThisMonth }
}

/** Attack-surface view of the Watch List: discovery over 30 days, open alerts, and where the IPs are hosted. */
export function InsightPanels() {
  const { data, isLoading } = useWatchListSummary()
  const charts = data ? insightData(data) : undefined

  return (
    <section aria-label="Attack surface insights" className="mb-5 grid gap-4 lg:grid-cols-3">
      <Panel
        title="Discovery (last 30 days)"
        subtitle={
          charts
            ? `${charts.newThisMonth.toLocaleString('en-IN')} new subdomains found`
            : 'New subdomains found per day'
        }
      >
        {isLoading || !charts ? (
          <ChartSkeleton kind="line" />
        ) : (
          <LineChart data={charts.discovery} title="New subdomains per day" />
        )}
      </Panel>

      <Panel
        title="Open alerts on watched assets"
        subtitle={
          data ? `${data.openAlerts.total.toLocaleString('en-IN')} open alerts` : 'By severity'
        }
      >
        {isLoading || !charts ? (
          <ChartSkeleton kind="donut" />
        ) : (
          <DonutChart data={charts.alerts} title="Open alerts" />
        )}
      </Panel>

      <Panel
        title="Hosting networks"
        subtitle={
          data && data.countries.length > 0
            ? `Countries: ${data.countries.map((c) => `${c.name} (${c.count})`).join(', ')}`
            : 'Where your public IP addresses are hosted'
        }
      >
        {isLoading || !charts ? <ChartSkeleton kind="bar" /> : <BarChart data={charts.networks} />}
      </Panel>
    </section>
  )
}
