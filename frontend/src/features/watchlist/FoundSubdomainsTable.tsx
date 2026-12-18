import type { ReactNode } from 'react'
import { AdminTable } from '../admin/AdminTable'
import type { AdminColumn } from '../admin/AdminTable'
import { useTableState } from '../admin/use-table-state'
import { useFoundSubdomains } from './api'
import type { WatchListFoundSubdomain } from './api'
import { formatDay, STATE_LABELS } from './format'
import { StateBadge } from './StateBadge'

const columns: AdminColumn<WatchListFoundSubdomain>[] = [
  {
    key: 'name',
    header: 'Subdomain',
    hideable: false,
    render: (s) => (
      <div className="min-w-0">
        <span className="block truncate font-mono text-[12.5px] text-primary">{s.name}</span>
        <span className="mt-0.5 block truncate text-[11px] text-muted-foreground">
          {s.domain ? `Under ${s.domain}` : 'Main domain not in Asset Radar'}
          {s.addedAsIdentifier && ' · Added identifier'}
        </span>
      </div>
    ),
  },
  {
    key: 'state',
    header: 'State',
    render: (s) =>
      s.state ? (
        <StateBadge state={s.state} />
      ) : (
        <span className="text-[12px] text-muted-foreground">Not found yet</span>
      ),
  },
  {
    key: 'addresses',
    header: 'IP addresses',
    render: (s) =>
      s.addresses.length > 0 ? (
        <span className="font-mono text-[12px]">{s.addresses.join(', ')}</span>
      ) : (
        '—'
      ),
  },
  {
    key: 'detected',
    header: 'Detected',
    render: (s) => formatDay(s.firstSeenAt),
  },
]

/**
 * Subdomains tab: every subdomain found under all the organisation's domains, each with the main domain it is
 * under. Inactive ones (no longer resolving) stay listed with their label.
 */
export function FoundSubdomainsTable({
  tabs,
  toolbarTarget,
}: {
  tabs: ReactNode
  /** Where search, columns and filters go (the page header next to Export). */
  toolbarTarget?: HTMLElement | null
}) {
  const table = useTableState()
  const { data, isLoading, isFetching, error, refetch } = useFoundSubdomains(table.params)

  return (
    <AdminTable
      rows={data?.items}
      total={data?.totalCount}
      table={table}
      isLoading={isLoading || isFetching}
      error={error}
      onRetry={() => void refetch()}
      columns={columns}
      rowKey={(s) => s.name}
      tabs={tabs}
      toolbarInPanel
      toolbarTarget={toolbarTarget}
      searchPlaceholder="Search subdomain or main domain…"
      filters={[
        {
          key: 'state',
          label: 'State',
          options: (['New', 'Active', 'Inactive'] as const).map((s) => ({
            value: s,
            label: STATE_LABELS[s],
          })),
        },
      ]}
      emptyTitle="No subdomains found yet"
      emptyDescription="Subdomains appear here after the Asset Radar scans find them under your domains."
      minWidth={900}
    />
  )
}
