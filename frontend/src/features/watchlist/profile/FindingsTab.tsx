import { Link } from 'react-router'
import { Badge, severityTone } from '../../../components/ui/Badge'
import { AdminTable } from '../../admin/AdminTable'
import type { AdminColumn } from '../../admin/AdminTable'
import { formatDateTime } from '../../admin/format'
import { useTableState } from '../../admin/use-table-state'
import { useModuleRegistry } from '../../catalog/api'
import { AlertChips } from '../AlertChips'
import type { WatchListItem } from '../../workspace/api'
import { useAssetFindings } from './api'
import type { AssetFinding } from './api'
import { checkName } from './module-names'

const SEVERITIES = ['Critical', 'High', 'Medium', 'Low'].map((s) => ({ value: s, label: s }))

/**
 * Open alerts on the asset and everything found under it, most severe first. With `checks`, only those module
 * checks (a "check" tab such as Open Ports); without, every alert with the severity summary on top.
 */
export function FindingsTab({ item, checks }: { item: WatchListItem; checks?: string[] }) {
  const { data: modules } = useModuleRegistry()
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
        <div className="panel flex flex-wrap items-center gap-4 p-4">
          <div>
            <p className="text-[12.5px] text-muted-foreground">Open security findings</p>
            <p className="font-display text-3xl font-bold tabular-nums text-critical">
              {(item.openAlerts?.total ?? 0).toLocaleString('en-IN')}
            </p>
          </div>
          <AlertChips counts={item.openAlerts} />
        </div>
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
