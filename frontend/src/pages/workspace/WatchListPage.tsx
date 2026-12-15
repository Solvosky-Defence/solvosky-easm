import { Database, Eye, EyeOff } from 'lucide-react'
import { cn } from '../../lib/cn'
import { useState } from 'react'
import { AdminTable } from '../../features/admin/AdminTable'
import type { AdminColumn } from '../../features/admin/AdminTable'
import { RowButton, StatusBadge } from '../../features/admin/ui'
import { useTableState } from '../../features/admin/use-table-state'
import { AlertChips, topSeverity } from '../../features/watchlist/AlertChips'
import { useWatchList, useWatchListSummary } from '../../features/watchlist/api'
import { ExportControls } from '../../features/watchlist/ExportControls'
import { ExposureStrip } from '../../features/watchlist/ExposureStrip'
import { FoundSubdomainsTable } from '../../features/watchlist/FoundSubdomainsTable'
import { countText, formatDay, monitorSince, monitorStatus } from '../../features/watchlist/format'
import { GroupTabs } from '../../features/watchlist/GroupTabs'
import { GROUPS_WITH_FINDINGS } from '../../features/watchlist/groups'
import type { WatchListGroup } from '../../features/watchlist/groups'
import { IdentifierDetails } from '../../features/watchlist/IdentifierDetails'
import { InsightPanels } from '../../features/watchlist/InsightPanels'
import { SummaryCards } from '../../features/watchlist/SummaryCards'
import { can, PERMISSIONS } from '../../features/workspace/access'
import { useMe } from '../../features/workspace/api'
import type { WatchListItem } from '../../features/workspace/api'
import { PageHeader } from '../PageHeader'

/** Left stripe of a row: the highest severity with open alerts (none = transparent). */
const RISK_STRIPE: Record<string, string> = {
  critical: 'border-critical',
  high: 'border-high',
  medium: 'border-medium',
  low: 'border-low',
  none: 'border-transparent',
}

const STATUS_OPTIONS = [
  { value: 'Verified', label: 'Active' },
  { value: 'Pending', label: 'Pending' },
  { value: 'Rejected', label: 'Rejected' },
]

/**
 * Watch List for Org Admins and Security Analysts (spec FR-WL-01): everything SolvoSky monitors for the
 * organisation, one tab per identifier kind, and what the scans found under domains, subdomains and IPs.
 * Read-only – identifiers are added and removed by SolvoSky support in the CPanel.
 */
export function WatchListPage() {
  const { data: me } = useMe()
  const { data: summary } = useWatchListSummary()
  const [group, setGroup] = useState<WatchListGroup>('domains')
  const table = useTableState({ group })
  const { data, isLoading, isFetching, error, refetch } = useWatchList(table.params)
  const [openId, setOpenId] = useState<string | null>(null)

  const withFindings = GROUPS_WITH_FINDINGS.includes(group)
  const organization = me?.organization
  const toggle = (id: string) => setOpenId((current) => (current === id ? null : id))

  function changeGroup(next: WatchListGroup) {
    setGroup(next)
    setOpenId(null)
    table.setPage(1)
  }

  const columns: AdminColumn<WatchListItem>[] = [
    {
      key: 'asset',
      header: 'Asset value',
      hideable: false,
      render: (item) => (
        <div
          className={cn(
            'min-w-0 border-l-2 pl-2.5',
            RISK_STRIPE[topSeverity(item.openAlerts) ?? 'none'],
          )}
        >
          <span className="block truncate font-mono text-[12.5px] text-primary">{item.value}</span>
          <span className="mt-0.5 block text-[11px] text-muted-foreground">{item.typeName}</span>
        </div>
      ),
    },
    {
      key: 'since',
      header: 'Monitor since',
      render: (item) => formatDay(monitorSince(item)),
    },
    {
      key: 'status',
      header: 'Status',
      render: (item) => <StatusBadge status={monitorStatus(item.status)} />,
    },
    ...(withFindings
      ? [
          {
            key: 'subdomains',
            header: 'Subdomains found',
            className: 'tabular-nums',
            render: (item: WatchListItem) => countText(item.subdomains),
          },
          {
            key: 'addresses',
            header: 'IPs found',
            className: 'tabular-nums',
            render: (item: WatchListItem) => countText(item.addresses),
          },
          {
            key: 'alerts',
            header: 'Open alerts',
            render: (item: WatchListItem) => <AlertChips counts={item.openAlerts} />,
          },
        ]
      : []),
    {
      key: 'action',
      header: 'Action',
      hideable: false,
      render: (item) => {
        const open = openId === item.id
        return (
          <RowButton
            aria-expanded={open}
            aria-label={`${open ? 'Hide' : 'View'} details of ${item.value}`}
            title={open ? 'Hide details' : 'View details'}
            className="size-8 justify-center px-0"
            onClick={() => toggle(item.id)}
          >
            {open ? (
              <EyeOff className="size-4" aria-hidden="true" />
            ) : (
              <Eye className="size-4" aria-hidden="true" />
            )}
          </RowButton>
        )
      },
    },
  ]

  // Tabs shared by the identifier tabs and the Subdomains tab (every subdomain found under all main domains).
  const panel = {
    tabs: (
      <GroupTabs
        active={group}
        counts={summary && { ...summary.groups, subdomains: summary.subdomainsListed }}
        onChange={changeGroup}
      />
    ),
  }

  return (
    <div>
      <PageHeader
        title="Watch List"
        icon={Database}
        accent="primary"
        description={['Operations', organization?.name, organization?.rootDomain]
          .filter(Boolean)
          .join(' · ')}
        actions={
          can(me, PERMISSIONS.reportsGenerate) && (
            <ExportControls
              key={group}
              params={group === 'subdomains' ? {} : table.params}
              initialView={group === 'subdomains' ? 'subdomains' : 'identifiers'}
            />
          )
        }
      />

      <SummaryCards />
      <ExposureStrip />
      <InsightPanels />

      {group === 'subdomains' ? (
        <FoundSubdomainsTable {...panel} />
      ) : (
        <AdminTable
          {...panel}
          rows={data?.items}
          total={data?.totalCount}
          table={table}
          isLoading={isLoading || isFetching}
          error={error}
          onRetry={() => void refetch()}
          columns={columns}
          rowKey={(item) => item.id}
          toolbarInPanel
          searchPlaceholder="Search records…"
          filters={[{ key: 'status', label: 'Status', options: STATUS_OPTIONS }]}
          emptyTitle="Nothing in this tab yet"
          emptyDescription="SolvoSky support adds the assets your organisation wants monitored."
          expandedRow={(item) => (openId === item.id ? <IdentifierDetails item={item} /> : null)}
          minWidth={withFindings ? 1100 : 760}
        />
      )}
    </div>
  )
}
