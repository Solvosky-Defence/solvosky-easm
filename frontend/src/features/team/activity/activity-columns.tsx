import { cn } from '../../../lib/cn'
import type { AdminColumn } from '../../admin/AdminTable'
import { formatDateTime } from '../../admin/format'
import type { ActivityEntry } from './api'
import { actionLabel, CATEGORY_TONE, labelOf, RESOURCE_LABELS } from './labels'

/** Time, actor (name and role), action badge, resource, details and IP address – all plain text. */
export const activityColumns: AdminColumn<ActivityEntry>[] = [
  {
    key: 'time',
    header: 'Time',
    hideable: false,
    render: (a) => (
      <span className="whitespace-nowrap font-mono text-[12px] text-muted-foreground">
        {formatDateTime(a.occurredAt)}
      </span>
    ),
  },
  {
    key: 'actor',
    header: 'Actor',
    render: (a) => (
      <div className="min-w-0">
        <span className="block truncate font-semibold">{a.actorName}</span>
        <span className="block text-[11px] text-muted-foreground">{a.actorRole}</span>
      </div>
    ),
  },
  {
    key: 'action',
    header: 'Action',
    hideable: false,
    render: (a) => (
      <span
        className={cn(
          'inline-flex rounded-md border px-2 py-1 text-[11.5px] font-semibold',
          CATEGORY_TONE[a.category] ?? 'border-border bg-surface-2 text-foreground',
        )}
      >
        {actionLabel(a.action)}
      </span>
    ),
  },
  { key: 'resource', header: 'Resource', render: (a) => labelOf(RESOURCE_LABELS, a.targetType) },
  {
    key: 'details',
    header: 'Details',
    render: (a) => (
      <span className="block max-w-[28rem] truncate text-[12.5px]" title={a.summary}>
        {a.summary}
      </span>
    ),
  },
  {
    key: 'ip',
    header: 'IP address',
    render: (a) => (
      <span className="font-mono text-[12px] text-muted-foreground">{a.ipAddress ?? '—'}</span>
    ),
  },
]
