import { Network } from 'lucide-react'
import { useState } from 'react'
import { SpiderMap } from '../../features/watchlist/spider/SpiderMap'
import { can, PERMISSIONS } from '../../features/workspace/access'
import { useMe } from '../../features/workspace/api'
import { PageHeader } from '../PageHeader'

/**
 * SpiderMap of AssetScope for Org Admins and Security Analysts: a drill-down web of the organisation's identifiers
 * and what the scans found under them. Read-only; the API checks the AssetScope permission on every request.
 */
export function SpiderMapPage() {
  const { data: me } = useMe()
  const organization = me?.organization
  // Search and export sit in the header row (the map renders them there).
  const [headerHost, setHeaderHost] = useState<HTMLDivElement | null>(null)

  return (
    <div>
      <PageHeader
        title="SpiderMap"
        breadcrumbs={[{ label: 'Asset Radar' }, { label: 'SpiderMap' }]}
        icon={Network}
        accent="cyan"
        description={['Operations', organization?.name, organization?.rootDomain]
          .filter(Boolean)
          .join(' · ')}
        actions={
          <div
            ref={setHeaderHost}
            className="flex flex-wrap items-center justify-end gap-2"
            role="group"
            aria-label="Search and export"
          />
        }
      />
      <SpiderMap canExport={can(me, PERMISSIONS.reportsGenerate)} headerTarget={headerHost} />
    </div>
  )
}
