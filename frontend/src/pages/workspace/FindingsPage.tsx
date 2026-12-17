import { ShieldAlert } from 'lucide-react'
import { useCallback, useMemo, useState } from 'react'
import { useRowSelection } from '../../components/data-table/selection/use-row-selection'
import { AdminTable } from '../../features/admin/AdminTable'
import type { AdminFilter } from '../../features/admin/AdminTable'
import { ExportMenu } from '../../features/admin/history/ExportMenu'
import {
  FINDINGS_EXPORT_URL,
  useFindingAssignees,
  useFindingQueue,
  useFindingQueueSummary,
} from '../../features/findings/api'
import type { QueueFinding } from '../../features/findings/api'
import { FindingQueueDrawer } from '../../features/findings/drawer/FindingQueueDrawer'
import { queueColumns } from '../../features/findings/queue-columns'
import { FindingBulkActions } from '../../features/modules/FindingBulkActions'
import {
  assigneeOptions,
  DAY_OPTIONS,
  moduleOptions,
  QUEUE_FILTER_KEYS,
  SEVERITY_OPTIONS,
  SORT_OPTIONS,
  STATUS_OPTIONS,
  subModuleOptions,
} from '../../features/findings/queue-options'
import { QueueQuickFilters } from '../../features/findings/QueueQuickFilters'
import { useUrlTableState } from '../../features/findings/use-url-table-state'
import { SeverityCards } from '../../features/watchlist/profile/findings/SeverityCards'
import { can, PERMISSIONS } from '../../features/workspace/access'
import { useMe } from '../../features/workspace/api'
import { PageHeader } from '../PageHeader'

/**
 * Findings (SRS 5.6): one triage queue over every module in the subscription. Open findings per severity on
 * cards, quick "Assigned to me" / "Unassigned" toggles, the table with search, filters and sort (all kept in the
 * URL), CSV/PDF export of the filtered view, and an investigation drawer per finding.
 */
export function FindingsPage() {
  const { data: me } = useMe()
  const base = useUrlTableState(QUEUE_FILTER_KEYS)
  const { data: summary } = useFindingQueueSummary()
  const { data: people } = useFindingAssignees()
  const { data, isLoading, isFetching, error, refetch } = useFindingQueue(base.params)
  const [selected, setSelected] = useState<QueueFinding | null>(null)
  const [bulkError, setBulkError] = useState<string | null>(null)
  const canChangeStatus = can(me, PERMISSIONS.findingsStatusChange)
  const canExport = can(me, PERMISSIONS.reportsGenerate)
  // Ticked rows for bulk actions; cleared when the search or filters change (not when paging or sorting).
  const selection = useRowSelection(
    JSON.stringify({ ...base.params, page: undefined, pageSize: undefined, sort: undefined }),
  )

  // A new module clears its sub-module in the same URL change.
  const table = {
    ...base,
    setFilter: (key: string, value: string) =>
      key === 'module'
        ? base.setFilters({ module: value, subModule: '' })
        : base.setFilter(key, value),
  }

  // The drawer follows the list, so a status or assignee change shows at once.
  const current = selected ? (data?.items.find((f) => f.id === selected.id) ?? selected) : null
  const columns = useMemo(() => queueColumns(setSelected), [])
  const close = useCallback(() => setSelected(null), [])

  const filters: AdminFilter<QueueFinding>[] = [
    { key: 'module', label: 'Module', options: moduleOptions(summary?.modules) },
    ...(table.filters.module
      ? [
          {
            key: 'subModule',
            label: 'Sub-module',
            options: subModuleOptions(summary?.modules, table.filters.module),
          },
        ]
      : []),
    { key: 'severity', label: 'Severity', options: SEVERITY_OPTIONS },
    { key: 'status', label: 'Status', options: STATUS_OPTIONS },
    { key: 'assignee', label: 'Assignee', options: assigneeOptions(people) },
    { key: 'days', label: 'Last seen', options: DAY_OPTIONS },
    { key: 'sort', label: 'Sort (default: risk)', options: SORT_OPTIONS },
  ]

  return (
    <>
      <PageHeader
        title="Findings"
        description="Every finding from your subscribed modules in one queue, riskiest first."
        icon={ShieldAlert}
        actions={
          canExport ? <ExportMenu url={FINDINGS_EXPORT_URL} params={table.params} /> : undefined
        }
      />
      <div className="space-y-3">
        {bulkError && (
          <p
            role="alert"
            className="rounded-lg border border-critical/30 bg-critical/10 px-3 py-2 text-xs text-critical"
          >
            {bulkError}
          </p>
        )}
        <SeverityCards
          open={summary?.open}
          selected={table.filters.severity}
          onSelect={(severity) => table.setFilter('severity', severity ?? '')}
        />
        <QueueQuickFilters
          assignee={table.filters.assignee}
          mine={summary?.assignedToMe}
          unassigned={summary?.unassigned}
          onChange={(value) => table.setFilter('assignee', value)}
        />
        <AdminTable
          rows={data?.items}
          total={data?.totalCount}
          table={table}
          isLoading={isLoading || isFetching}
          error={error}
          onRetry={() => void refetch()}
          columns={columns}
          rowKey={(f) => f.id}
          searchPlaceholder="Search ID, finding, asset, IP, module or country…"
          filters={filters}
          emptyTitle="No findings match"
          emptyDescription="Nothing in your subscribed modules matches these filters. Clear them to see every finding."
          minWidth={1180}
          selection={canChangeStatus || canExport ? selection : undefined}
          bulkActions={
            canChangeStatus || canExport ? (
              <FindingBulkActions
                selection={selection}
                canChangeStatus={canChangeStatus}
                exportUrl={canExport ? FINDINGS_EXPORT_URL : null}
                formats={['csv', 'pdf']}
                onError={setBulkError}
              />
            ) : undefined
          }
        />
      </div>
      <FindingQueueDrawer
        finding={current}
        onClose={close}
        canChangeStatus={canChangeStatus}
        canAssign={can(me, PERMISSIONS.findingsAssign)}
        canComment={can(me, PERMISSIONS.findingsComment)}
      />
    </>
  )
}
