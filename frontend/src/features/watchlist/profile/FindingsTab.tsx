import { Link } from 'react-router'
import { Badge, severityTone } from '../../../components/ui/Badge'
import { AdminTable } from '../../admin/AdminTable'
import type { AdminColumn } from '../../admin/AdminTable'
import { formatDateTime } from '../../admin/format'
import { useTableState } from '../../admin/use-table-state'
import { useModuleRegistry } from '../../catalog/api'
import { X } from 'lucide-react'
import type { WatchListItem } from '../../workspace/api'
import { useAssetFindings, useAssetFindingSummary } from './api'
import type { AssetFinding, Severity } from './api'
import { ModuleFindingsTable } from './findings/ModuleFindingsTable'
import { SeverityCards } from './findings/SeverityCards'
import { checkName } from './module-names'

const SEVERITIES = ['Critical', 'High', 'Medium', 'Low'].map((s) => ({ value: s, label: s }))

/**
 * Open alerts on the asset and everything found under it, most severe first. With `checks`, only those module
 * checks (a "check" tab such as Open Ports). Without, the Findings tab: one card per severity, the findings per
 * module (open and resolved, with a link to the module), and the alert list, which the cards and modules filter.
 */
export function FindingsTab({ item, checks }: { item: WatchListItem; checks?: string[] }) {
  const { data: modules } = useModuleRegistry()
  const summaryQuery = useAssetFindingSummary(item.id)
  const summary = summaryQuery.data
  const table = useTableState(checks ? { checks: checks.join(',') } : {})
  const { data, isLoading, isFetching, error, refetch } = useAssetFindings(item.id, table.params)

  const columns: AdminColumn<AssetFinding>[] = [
    {
      key: 'reference',
      header: 'Alert ID',
      hideable: false,
      render: (f) => <span className="font-mono text-[12px] text-cyan">{f.reference}</span>,
    },
    {
      key: 'title',
      header: 'Asset',
      render: (f) => (
        <div className="min-w-0">
          <span className="block truncate font-mono text-[12.5px]">{f.title}</span>
          {f.note && (
            <span className="mt-0.5 block truncate text-[11px] text-muted-foreground">
              {f.note}
            </span>
          )}
        </div>
      ),
    },
    {
      key: 'check',
      header: 'Check',
      render: (f) => {
        const check = checkName(modules, f.moduleCode, f.subModuleCode)
        return check.to ? (
          <Link to={check.to} className="hover:text-primary hover:underline">
            {check.label}
          </Link>
        ) : (
          check.label
        )
      },
    },
    {
      key: 'severity',
      header: 'Severity',
      render: (f) => (
        <Badge tone={severityTone(f.severity)} dot>
          {f.severity}
        </Badge>
      ),
    },
    { key: 'lastSeen', header: 'Last seen', render: (f) => formatDateTime(f.lastSeenAt) },
  ]

  return (
    <div className="space-y-3">
      {!checks && (
        <>
          <SeverityCards
            open={summary?.open}
            selected={table.filters.severity}
            onSelect={(severity?: Severity) => table.setFilter('severity', severity ?? '')}
          />
          {summaryQuery.error ? (
            <div
              role="alert"
              className="panel flex flex-wrap items-center justify-between gap-3 p-4 text-[13px]"
            >
              <span>
                The findings summary could not be loaded. The list below still shows every open
                finding.
              </span>
              <button
                type="button"
                onClick={() => void summaryQuery.refetch()}
                className="rounded-lg border border-border px-3 py-1.5 font-medium hover:bg-accent focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
              >
                Try again
              </button>
            </div>
          ) : (
            <ModuleFindingsTable
              modules={summary?.modules}
              selected={table.filters.module}
              onSelect={(code) => table.setFilter('module', code ?? '')}
            />
          )}
          {table.filters.module && (
            <p className="flex items-center gap-2 text-[12.5px] text-muted-foreground">
              Showing open findings of{' '}
              <b className="text-foreground">
                {summary?.modules.find((m) => m.code === table.filters.module)?.name ??
                  table.filters.module}
              </b>
              <button
                type="button"
                onClick={() => table.setFilter('module', '')}
                className="inline-flex items-center gap-1 rounded-md border border-border px-2 py-0.5 hover:bg-accent focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
              >
                <X className="size-3" aria-hidden="true" />
                Show all
              </button>
            </p>
          )}
        </>
      )}
      <AdminTable
        rows={data?.items}
        total={data?.totalCount}
        table={table}
        isLoading={isLoading || isFetching}
        error={error}
        onRetry={() => void refetch()}
        columns={columns}
        rowKey={(f) => f.id}
        searchPlaceholder="Search alert ID or asset…"
        filters={[{ key: 'severity', label: 'Severity', options: SEVERITIES }]}
        emptyTitle={checks ? 'Nothing found by this check' : 'No open findings'}
        emptyDescription="Nothing needs attention on this asset right now."
        minWidth={820}
      />
    </div>
  )
}
