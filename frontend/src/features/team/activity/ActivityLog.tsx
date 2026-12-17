import { useEffect, useState } from 'react'
import { AdminTable } from '../../admin/AdminTable'
import { useTableState } from '../../admin/use-table-state'
import { useActivity, useActivityOptions } from './api'
import type { ActivityParams, ActivityScope } from './api'
import { activityColumns } from './activity-columns'
import { actorsFor } from './actors'
import { ActivityExport } from './ActivityExport'
import { ActivityFilters, EMPTY_FILTERS } from './ActivityFilters'
import type { ActivityFilterValues } from './ActivityFilters'

/**
 * The organisation's activity log, newest first: sign-ins, pages opened, findings work, identifiers, takedowns,
 * exports and changes to users – Admin Activity (Org Admins, SolvoSky support, system) or User Activity (Analysts).
 * Filters by search, people, action type, resource type and dates; CSV/PDF export with the same filters (only with
 * the export permission).
 */
export function ActivityLog({ scope, canExport }: { scope: ActivityScope; canExport: boolean }) {
  const table = useTableState()
  const { data: options } = useActivityOptions()
  const [filters, setFilters] = useState<ActivityFilterValues>(EMPTY_FILTERS)
  const [search, setSearch] = useState('')

  // The search box reaches the API once the user stops typing.
  useEffect(() => {
    const id = window.setTimeout(() => setSearch(filters.search.trim()), 300)
    return () => window.clearTimeout(id)
  }, [filters.search])

  const query: Omit<ActivityParams, 'page' | 'pageSize'> = {
    scope,
    search: search || undefined,
    actor: filters.actor,
    category: filters.category || undefined,
    resource: filters.resource || undefined,
    from: filters.from || undefined,
    to: filters.to || undefined,
  }
  const { data, isLoading, isFetching, error, refetch } = useActivity({
    ...query,
    page: table.page,
    pageSize: table.pageSize,
  })

  function change(next: ActivityFilterValues) {
    setFilters(next)
    table.setPage(1)
  }

  return (
    <div className="space-y-3">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <p className="text-[13px] text-muted-foreground">
          {scope === 'users'
            ? 'What your Analysts did: sign-ins, pages opened, findings work and exports.'
            : 'What your Org Admins did, and changes made by SolvoSky support or the system.'}
        </p>
        {canExport && <ActivityExport params={query} />}
      </div>
      <ActivityFilters
        values={filters}
        onChange={change}
        actors={actorsFor(options?.actors ?? [], scope)}
        categories={options?.categories ?? []}
        resources={options?.resources ?? []}
      />
      <AdminTable
        rows={data?.items}
        total={data?.totalCount}
        table={table}
        toolbar={false}
        isLoading={isLoading || isFetching}
        error={error}
        onRetry={() => void refetch()}
        columns={activityColumns}
        rowKey={(a) => a.id}
        emptyTitle="No activity found"
        emptyDescription="Nothing matches these filters. Sign-ins, pages opened and changes show here."
        minWidth={1040}
      />
    </div>
  )
}
