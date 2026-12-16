import { AdminTable } from '../admin/AdminTable'
import type { AdminColumn } from '../admin/AdminTable'
import { formatDateTime } from '../admin/format'
import { useTableState } from '../admin/use-table-state'
import { useTeamActivity } from '../workspace/team-api'
import type { TeamActivity } from '../workspace/team-api'
import { actionLabel } from './member-text'

const columns: AdminColumn<TeamActivity>[] = [
  { key: 'when', header: 'When', render: (a) => formatDateTime(a.occurredAt) },
  { key: 'who', header: 'By', render: (a) => a.actorName },
  {
    key: 'what',
    header: 'Change',
    hideable: false,
    render: (a) => (
      <div className="min-w-0">
        <span className="block font-semibold">{actionLabel(a.action)}</span>
        <span className="block truncate text-[12px] text-muted-foreground" title={a.summary}>
          {a.summary}
        </span>
      </div>
    ),
  },
]

/** Changes to the organisation's users, newest first (from the audit log; SolvoSky staff stay anonymous). */
export function TeamActivityTab() {
  const table = useTableState()
  const { data, isLoading, isFetching, error, refetch } = useTeamActivity(table.params)

  return (
    <AdminTable
      rows={data?.items}
      total={data?.totalCount}
      table={table}
      isLoading={isLoading || isFetching}
      error={error}
      onRetry={() => void refetch()}
      columns={columns}
      rowKey={(a) => a.id}
      searchPlaceholder="Search activity…"
      emptyTitle="No activity yet"
      emptyDescription="Invitations, renames, suspensions and account recovery show here."
      minWidth={720}
    />
  )
}
