import { AdminTable } from '../admin/AdminTable'
import type { AdminColumn } from '../admin/AdminTable'
import { formatDateTime } from '../admin/format'
import { Stacked } from '../admin/ui'
import { useTableState } from '../admin/use-table-state'
import { useWatchListAddresses } from './api'
import type { WatchListAddress } from './api'
import { locationText, moreText, networkText } from './format'

const columns: AdminColumn<WatchListAddress>[] = [
  {
    key: 'ip',
    header: 'IP address',
    hideable: false,
    render: (a) => <Stacked mono main={a.ip} sub={a.version} />,
  },
  {
    key: 'hosts',
    header: 'Hosts on this IP',
    className: 'min-w-64',
    render: (a) =>
      a.hostCount === 0 ? (
        '—'
      ) : (
        <Stacked
          main={`${a.hostCount.toLocaleString('en-IN')} ${a.hostCount === 1 ? 'host' : 'hosts'}`}
          sub={[a.hosts.join(', '), moreText(a.hosts.length, a.hostCount)]
            .filter(Boolean)
            .join(' ')}
        />
      ),
  },
  { key: 'network', header: 'Network', render: (a) => networkText(a.asn, a.network) },
  { key: 'location', header: 'Location', render: (a) => locationText(a.city, a.country) },
  {
    key: 'lastSeen',
    header: 'Last seen',
    render: (a) => (a.lastSeenAt ? formatDateTime(a.lastSeenAt) : '—'),
  },
]

/** Public IP addresses found under one identifier, with the hosts on each and the network that owns it. */
export function AddressList({ identifierId }: { identifierId: string }) {
  const table = useTableState({}, 10)
  const { data, isLoading, isFetching, error, refetch } = useWatchListAddresses(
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
      rowKey={(a) => a.ip}
      searchPlaceholder="Search IP or host…"
      emptyTitle="No IP addresses found yet"
      emptyDescription="Addresses appear here once the scans resolve this identifier's hosts."
      minWidth={720}
    />
  )
}
