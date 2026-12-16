import { useState } from 'react'
import { formatDateTime } from '../../admin/format'
import { useWatchListSummary } from '../api'
import { isNameType } from '../format'
import { KpiCard } from '../kpi/KpiCard'
import { RangeSwitch } from '../kpi/RangeSwitch'
import type { TrendDays } from '../kpi/api'
import { AlertsByCheck } from './AlertsByCheck'
import { useAssetTrends } from './api'
import type { AssetProfile } from './api'
import { buildAssetKpis } from './asset-kpis'
import { FactList } from './FactList'
import { assetFacts, monitoringStatus, scanHealth } from './rules'
import type { Fact } from './rules'
import { typeFacts } from './type-facts'

function monitoringFacts(profile: AssetProfile): Fact[] {
  const health = profile.scanHealth
  return [
    monitoringStatus(profile.identifier.status),
    {
      label: 'Last scan finished',
      value: health.lastFinishedAt ? formatDateTime(health.lastFinishedAt) : '—',
    },
    scanHealth(health.lastStatus),
    { label: 'Scans in the last 30 days', value: health.scansLast30Days.toLocaleString('en-IN') },
  ]
}

/**
 * Overview of one asset: gauge cards with trends for the chosen range (clicking a card opens its tab), then the asset
 * information and monitoring summary.
 */
export function OverviewTab({
  profile,
  onOpenTab,
}: {
  profile: AssetProfile
  onOpenTab: (tab: string) => void
}) {
  const [days, setDays] = useState<TrendDays>(30)
  const { data: trends } = useAssetTrends(profile.identifier.id, days)
  const { data: org } = useWatchListSummary()
  const name = isNameType(profile.identifier.type)
  const kpis = buildAssetKpis(profile, trends, org)

  return (
    <div className="space-y-4">
      <div className="flex justify-end">
        <RangeSwitch days={days} onDays={setDays} />
      </div>
      <div
        className={`grid gap-4 sm:grid-cols-2 ${kpis.length === 4 ? 'xl:grid-cols-4' : 'xl:grid-cols-3'}`}
      >
        {kpis.map((kpi) => (
          <KpiCard
            key={kpi.key}
            kpi={kpi}
            days={trends?.days ?? []}
            rangeDays={days}
            onSelect={kpi.tab ? () => onOpenTab(kpi.tab!) : undefined}
          />
        ))}
      </div>
      <div className="grid gap-4 lg:grid-cols-2">
        <FactList
          title="Asset Information"
          facts={name ? assetFacts(profile) : typeFacts(profile)}
        />
        <FactList title="Monitoring Summary" facts={monitoringFacts(profile)} />
      </div>
      {!name && <AlertsByCheck checks={profile.alertsByCheck} />}
    </div>
  )
}
