import { Panel } from '../../../components/ui/Panel'
import { ChartSkeleton } from '../../../components/ui/Skeleton'
import { MapCanvas } from '../graph/MapCanvas'
import { DiscoveryCombo } from '../insights/DiscoveryCombo'
import { SeverityRadial } from '../insights/SeverityRadial'
import { TrendChart } from '../insights/TrendChart'
import { ChartUnavailable } from '../insights/ChartUnavailable'
import type { TrendDays } from '../kpi/api'
import { isAddressType, isNameType } from '../format'
import { useAssetGraph, useAssetTrends } from './api'
import type { AssetProfile } from './api'

/**
 * Graphs of one asset: its attack-surface fan (subdomains and IPs, or the hosts on an IP), how it grew over the
 * range, and its open alerts by severity and over time. Every chart answers hover and focus.
 */
export function AssetCharts({
  profile,
  days,
  onOpenTab,
}: {
  profile: AssetProfile
  days: TrendDays
  onOpenTab: (tab: string) => void
}) {
  const item = profile.identifier
  const { data: trends, error: trendsError } = useAssetTrends(item.id, days)
  const hasMap = isNameType(item.type) || isAddressType(item.type)
  const { data: node, error: graphError } = useAssetGraph(item.id, hasMap)
  const alerts = item.openAlerts ?? { critical: 0, high: 0, medium: 0, low: 0, total: 0 }

  return (
    <div className="space-y-4">
      {hasMap && (
        <Panel
          title={isNameType(item.type) ? 'Asset map' : 'Hosts on this IP'}
          subtitle={
            node
              ? `${node.childrenTotal.toLocaleString('en-IN')} found under ${item.value}, riskiest first`
              : 'What was found under this asset'
          }
        >
          {graphError ? (
            <ChartUnavailable />
          ) : node ? (
            <div className="rounded-xl border border-border bg-surface-2/40 p-2">
              <MapCanvas
                node={node}
                onOpen={() => onOpenTab(isNameType(item.type) ? 'subdomains' : 'linked')}
              />
            </div>
          ) : (
            <ChartSkeleton kind="line" />
          )}
        </Panel>
      )}

      <div className={`grid gap-4 ${isNameType(item.type) ? 'xl:grid-cols-2' : ''}`}>
        {isNameType(item.type) && (
          <Panel
            title={`Discovery (last ${days} days)`}
            subtitle="Live subdomains over time and new ones per day"
          >
            {trendsError ? (
              <ChartUnavailable />
            ) : trends ? (
              <div className="space-y-3">
                <DiscoveryCombo
                  days={trends.days}
                  totals={trends.subdomains}
                  found={trends.newSubdomains}
                />
              </div>
            ) : (
              <ChartSkeleton kind="line" />
            )}
          </Panel>
        )}
        <Panel title="Open alerts" subtitle="By severity and over time">
          <div className="space-y-4">
            <SeverityRadial alerts={alerts} />
            {trendsError ? (
              <ChartUnavailable />
            ) : trends ? (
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
            ) : (
              <ChartSkeleton kind="line" />
            )}
          </div>
        </Panel>
      </div>
    </div>
  )
}
