import { AdminTable } from '../../admin/AdminTable'
import type { AdminColumn } from '../../admin/AdminTable'
import { useTableState } from '../../admin/use-table-state'
import { formatDay } from '../format'
import { StateBadge } from '../StateBadge'
import { useLinkedDomains } from './api'
import type { LinkedDomain } from './api'

const columns: AdminColumn<LinkedDomain>[] = [
  {
    key: 'name',
    header: 'Domain',
    hideable: false,
    render: (d) => (
      <div className="min-w-0">
        <span className="block truncate font-mono text-[12.5px] text-primary">{d.name}</span>
        {d.name !== d.rootDomain && (
          <span className="mt-0.5 block truncate text-[11px] text-muted-foreground">
            Under {d.rootDomain}
          </span>
        )}
      </div>
    ),
  },
  { key: 'state', header: 'State', render: (d) => <StateBadge state={d.state} /> },
  { key: 'detected', header: 'Detected', render: (d) => formatDay(d.firstSeenAt) },
]

/** Domains and subdomains of the organisation that point at this IP address. */
export function LinkedDomainsTab({ id }: { id: string }) {
  const table = useTableState({}, 10)
  const { data, isLoading, isFetching, error, refetch } = useLinkedDomains(id, table.params)

  return (
    <AdminTable
      rows={data?.items}
      total={data?.totalCount}
      table={table}
      isLoading={isLoading || isFetching}
      error={error}
      onRetry={() => void refetch()}
      columns={columns}
      rowKey={(d) => d.name}
      searchPlaceholder="Search domains…"
      emptyTitle="No linked domains yet"
      emptyDescription="Domains appear here when the scans find them pointing at this IP address."
      minWidth={640}
    />
  )
}
