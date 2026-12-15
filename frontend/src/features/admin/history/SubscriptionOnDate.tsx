import { CalendarSearch } from 'lucide-react'
import { useState } from 'react'
import type { ReactNode } from 'react'
import { toApiError } from '../../../lib/api/errors'
import { formatDate, formatMoney, todayIso } from '../format'
import { StatusBadge } from '../ui'
import { useModuleOptions } from '../use-module-options'
import { useSubscriptionOn } from './history-api'

/** "Subscription on a date": the plan, modules and seats the organization had at the end of a chosen day (IST). */
export function SubscriptionOnDate({ organizationId }: { organizationId: string }) {
  const [date, setDate] = useState('')
  const { data, isFetching, error } = useSubscriptionOn(organizationId, date || undefined)
  const { nameOf } = useModuleOptions()
  const notFound = error && toApiError(error).status === 404

  return (
    <section className="panel space-y-3 p-4" aria-label="Subscription on a date">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h3 className="text-sm font-semibold">Subscription on a date</h3>
          <p className="text-[12px] text-muted-foreground">
            Pick a day to see the plan, modules and seats the organization had at the end of it
            (IST).
          </p>
        </div>
        <label className="flex items-center gap-2 text-[12px]">
          <CalendarSearch className="size-4 text-muted-foreground" aria-hidden="true" />
          <span className="sr-only">Date</span>
          <input
            type="date"
            aria-label="Subscription date"
            className="h-8 rounded-lg border border-input bg-surface px-2 text-[12px] tabular-nums focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
            value={date}
            max={todayIso()}
            onChange={(e) => setDate(e.target.value)}
          />
        </label>
      </div>

      {date && isFetching && <p className="text-[12px] text-muted-foreground">Loading…</p>}
      {date && notFound && (
        <p className="text-[12px] text-muted-foreground">
          The organization had no subscription on {formatDate(date)}.
        </p>
      )}
      {date && error && !notFound && (
        <p role="alert" className="text-[12px] text-critical">
          The subscription for this date could not be loaded.
        </p>
      )}
      {date && data && !isFetching && (
        <dl className="grid gap-3 text-[12px] sm:grid-cols-2 lg:grid-cols-5">
          <Item label="Plan" value={data.plan} />
          <Item label="Status" value={<StatusBadge status={data.status} />} />
          <Item
            label="Period"
            value={`${formatDate(data.startsOn)} → ${formatDate(data.endsOn)}`}
          />
          <Item label="Amount" value={formatMoney(data.amount)} />
          <Item
            label="Seats"
            value={`${data.allowances.orgAdmins} admin · ${data.allowances.analysts} analyst · ${data.allowances.identifiers} identifiers`}
          />
          <Item
            className="sm:col-span-2 lg:col-span-5"
            label="Modules"
            value={data.modules.map(nameOf).join(', ') || 'No modules'}
          />
        </dl>
      )}
    </section>
  )
}

function Item({
  label,
  value,
  className,
}: {
  label: string
  value: ReactNode
  className?: string
}) {
  return (
    <div className={className}>
      <dt className="text-[11px] font-semibold uppercase tracking-wide text-muted-foreground">
        {label}
      </dt>
      <dd className="mt-0.5 font-medium">{value}</dd>
    </div>
  )
}
