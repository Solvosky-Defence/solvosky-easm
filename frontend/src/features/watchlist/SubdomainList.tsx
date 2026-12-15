import { AdminTable } from '../admin/AdminTable'
import type { AdminColumn } from '../admin/AdminTable'
import { useTableState } from '../admin/use-table-state'
import { useWatchListSubdomains } from './api'
import type { WatchListSubdomain } from './api'
import { formatDay, STATE_LABELS } from './format'
import { StateBadge } from './StateBadge'

const columns: AdminColumn<WatchListSubdomain>[] = [
  {
    key: 'name',
    header: 'Subdomain',
    hideable: false,
    render: (s) => (
      <span className="font-mono text-[12px]">
        {s.name}
        {s.wildcard && (
          <span className="ml-2 rounded-full bg-surface-2 px-2 py-0.5 font-sans text-[10px] font-semibold text-muted-foreground">
            Wildcard DNS
          </span>
        )}
      </span>
    ),
  },
  { key: 'state', header: 'State', render: (s) => <StateBadge state={s.state} /> },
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
  { key: 'detected', header: 'Detected', render: (s) => formatDay(s.firstSeenAt) },
]

/** Subdomains found under one identifier; inactive ones (no longer resolving) stay listed with their label. */
export function SubdomainList({ identifierId }: { identifierId: string }) {
  const table = useTableState({}, 10)
  const { data, isLoading, isFetching, error, refetch } = useWatchListSubdomains(
    identifierId,
    table.params,
  )

  return (
    <AdminTable
      rows={data?.items}
      total={data?.totalCount}
      table={table}
      isLoading={isLoading || isFetching}
      error={error}
      onRetry={() => void refetch()}
      columns={columns}
      rowKey={(s) => s.id}
      searchPlaceholder="Search subdomains…"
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
      emptyDescription="Subdomains appear here after the next Asset Radar scan finds them."
      minWidth={720}
    />
  )
}
