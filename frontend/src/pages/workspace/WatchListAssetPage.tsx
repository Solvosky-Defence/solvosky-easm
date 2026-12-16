import { useState } from 'react'
import { useParams } from 'react-router'
import { ErrorState } from '../../components/feedback/States'
import { Skeleton } from '../../components/ui/Skeleton'
import { AddressList } from '../../features/watchlist/AddressList'
import { useAssetProfile } from '../../features/watchlist/profile/api'
import type { AssetProfile } from '../../features/watchlist/profile/api'
import { AssetHeader } from '../../features/watchlist/profile/AssetHeader'
import { assetType } from '../../features/watchlist/profile/asset-types'
import type { TabSpec } from '../../features/watchlist/profile/asset-types'
import { CheckTab } from '../../features/watchlist/profile/CheckTab'
import { DnsTab } from '../../features/watchlist/profile/DnsTab'
import { FactList } from '../../features/watchlist/profile/FactList'
import { FindingsTab } from '../../features/watchlist/profile/FindingsTab'
import { HistoryTab } from '../../features/watchlist/profile/HistoryTab'
import { LinkedDomainsTab } from '../../features/watchlist/profile/LinkedDomainsTab'
import { OverviewTab } from '../../features/watchlist/profile/OverviewTab'
import { ProfileTabs } from '../../features/watchlist/profile/ProfileTabs'
import { typeFacts } from '../../features/watchlist/profile/type-facts'
import { WebSecurityTab } from '../../features/watchlist/profile/WebSecurityTab'
import { SubdomainList } from '../../features/watchlist/SubdomainList'

const GUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i

function TabContent({
  tab,
  profile,
  onOpenTab,
}: {
  tab: TabSpec
  profile: AssetProfile
  onOpenTab: (key: string) => void
}) {
  const item = profile.identifier
  switch (tab.kind) {
    case 'overview':
      return <OverviewTab profile={profile} onOpenTab={onOpenTab} />
    case 'details':
      return <FactList title={tab.label} facts={typeFacts(profile)} />
    case 'subdomains':
      return <SubdomainList identifierId={item.id} />
    case 'addresses':
      return <AddressList identifierId={item.id} />
    case 'linked':
      return <LinkedDomainsTab id={item.id} />
    case 'dns':
      return <DnsTab profile={profile} />
    case 'web':
      return <WebSecurityTab profile={profile} />
    case 'check':
      return <CheckTab key={tab.key} item={item} tab={tab} />
    case 'findings':
      return <FindingsTab item={item} />
    case 'history':
      return <HistoryTab id={item.id} />
  }
}

/**
 * Detail page of one Watch List asset (read-only, Org Admins and Security Analysts). The tabs follow the
 * identifier type: domains get DNS and web security, IPs get linked domains, ports and reputation, BINs get
 * exposure monitoring, social profiles get impersonation, and so on. The API refuses other organisations' assets.
 */
export function WatchListAssetPage() {
  const { id = '' } = useParams()
  const validId = GUID.test(id)
  const { data, isLoading, error, refetch } = useAssetProfile(id, validId)
  const [tabKey, setTabKey] = useState('overview')

  if (!validId) return <ErrorState error={new Error('This asset does not exist.')} />
  if (isLoading) {
    return (
      <div role="status" className="space-y-4">
        <span className="sr-only">Loading asset…</span>
        <Skeleton className="h-16 w-80" />
        <Skeleton className="h-10 w-full" />
        <Skeleton className="h-64 w-full" />
      </div>
    )
  }
  if (error || !data) return <ErrorState error={error} onRetry={() => void refetch()} />

  const spec = assetType(data.identifier.type)
  const tab = spec.tabs.find((t) => t.key === tabKey) ?? spec.tabs[0]!

  return (
    <div>
      <AssetHeader
        item={data.identifier}
        icon={spec.icon}
        subtitle={spec.subtitle}
        lastScan={data.identifier.lastScannedAt ?? data.scanHealth.lastFinishedAt}
      />
      <ProfileTabs tabs={spec.tabs} active={tab.key} onChange={setTabKey} />
      <TabContent tab={tab} profile={data} onOpenTab={setTabKey} />
    </div>
  )
}
