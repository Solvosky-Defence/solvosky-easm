import { useState } from 'react'
import { AdminTable } from '../AdminTable'
import type { AdminColumn } from '../AdminTable'
import { ACTION_LABELS, useSubscriptionHistory } from '../api'
import type { SubscriptionEvent } from '../api'
import { formatDate, formatDateTime, formatMoney } from '../format'
import { Stacked, StatusBadge } from '../ui'
import { useModuleOptions } from '../use-module-options'
import { DateRangeFilter } from './DateRangeFilter'
import { ExportMenu } from './ExportMenu'
import { rangeParams } from './date-range'
import type { DateRange } from './date-range'
import { SubscriptionOnDate } from './SubscriptionOnDate'

/**
 * Organization → Subscription history: every creation, renewal, change, pause and allowance change (append-only),
 * with what changed, who changed it, a date filter, CSV/PDF export and "subscription on a date".
 */
export function SubscriptionHistory({ organizationId }: { organizationId: string }) {
  const [range, setRange] = useState<DateRange>({})
  const params = rangeParams(range)
  const history = useSubscriptionHistory(organizationId, params)
  const { nameOf } = useModuleOptions()

  const columns: AdminColumn<SubscriptionEvent>[] = [
    {
      key: 'at',
      header: 'Date / event',
      hideable: false,
      className: 'w-48',
      render: (h) => <Stacked main={formatDateTime(h.occurredAt)} sub={ACTION_LABELS[h.action]} />,
    },
    {
      key: 'changes',
      header: 'What changed',
      hideable: false,
      className: 'min-w-72',
      render: (h) => (
        <ul className="space-y-0.5 text-[12px]">
          {h.changes.map((change) => (
            <li key={change}>{change}</li>
          ))}
        </ul>
      ),
    },
    {
      key: 'plan',
      header: 'Plan / modules',
      render: (h) => (
        <Stacked main={h.plan} sub={h.modules.map(nameOf).join(', ') || 'No modules'} />
      ),
    },
    {
      key: 'period',
      header: 'Start → end',
      render: (h) => `${formatDate(h.startsOn)} → ${formatDate(h.endsOn)}`,
    },
    { key: 'amount', header: 'Amount', render: (h) => formatMoney(h.amount) },
    {
      key: 'allowances',
      header: 'Allowances',
      render: (h) =>
        `${h.allowances.orgAdmins} admin · ${h.allowances.analysts} analyst · ${h.allowances.identifiers} identifiers`,
    },
    { key: 'status', header: 'Status', render: (h) => <StatusBadge status={h.status} /> },
    { key: 'by', header: 'Changed by', render: (h) => h.changedBy ?? 'System' },
  ]

  return (
    <div className="space-y-4">
      <SubscriptionOnDate organizationId={organizationId} />
      <AdminTable
        rows={history.data}
        isLoading={history.isLoading || history.isFetching}
        error={history.error}
        onRetry={() => void history.refetch()}
        columns={columns}
        rowKey={(h) => h.id}
        toolbar={false}
        minWidth={1200}
        title="Subscription history"
        subtitle="Every creation, renewal, change, pause and allowance change – append-only."
        headerActions={
          <>
            <DateRangeFilter value={range} onChange={setRange} />
            <ExportMenu
              url={`/admin/organizations/${organizationId}/subscription-history/export`}
              params={params}
            />
          </>
        }
        emptyTitle={range.from || range.to ? 'No changes in these dates' : 'No history yet'}
      />
    </div>
  )
}
