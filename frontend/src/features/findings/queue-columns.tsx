import { Eye, MessageSquare } from 'lucide-react'
import { Badge, severityTone } from '../../components/ui/Badge'
import { formatDateTime } from '../admin/format'
import type { AdminColumn } from '../admin/AdminTable'
import { RowButton } from '../admin/ui'
import type { QueueFinding } from './api'
import { STATUS_LABEL } from './queue-options'
import { RiskScore } from './RiskScore'

const STATUS_TONE = {
  Open: 'warning',
  Fixed: 'success',
  AcceptedRisk: 'neutral',
  FalsePositive: 'neutral',
} as const

/** Columns of the Findings page (FR-FND-03). The Alert ID and Finding columns cannot be hidden. */
export function queueColumns(onOpen: (finding: QueueFinding) => void): AdminColumn<QueueFinding>[] {
  return [
    {
      key: 'reference',
      header: 'Alert ID',
      hideable: false,
      render: (f) => (
        <button
          type="button"
          onClick={() => onOpen(f)}
          className="font-mono text-[12px] text-cyan hover:underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
        >
          {f.reference}
        </button>
      ),
    },
    {
      key: 'title',
      header: 'Finding',
      hideable: false,
      render: (f) => (
        <div className="min-w-0 max-w-72">
          <span className="block truncate font-medium" title={f.title}>
            {f.title}
          </span>
          {f.note && (
            <span
              className="mt-0.5 block truncate text-[11px] text-muted-foreground"
              title={f.note}
            >
              {f.note}
            </span>
          )}
        </div>
      ),
    },
    {
      key: 'module',
      header: 'Module',
      render: (f) => (
        <div className="min-w-0">
          <span className="block truncate">{f.moduleName}</span>
          <span className="block truncate text-[11px] text-muted-foreground">
            {f.subModuleName}
          </span>
        </div>
      ),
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
    { key: 'risk', header: 'Risk', render: (f) => <RiskScore risk={f.risk} /> },
    {
      key: 'asset',
      header: 'Asset / Indicator',
      render: (f) => (
        <span className="block max-w-56 truncate font-mono text-[12px]" title={f.asset}>
          {f.asset}
        </span>
      ),
    },
    {
      key: 'location',
      header: 'Location',
      render: (f) => f.location ?? <span className="text-muted-foreground">—</span>,
    },
    { key: 'lastSeen', header: 'Last seen', render: (f) => formatDateTime(f.lastSeenAt) },
    {
      key: 'status',
      header: 'Status',
      render: (f) => <Badge tone={STATUS_TONE[f.status]}>{STATUS_LABEL[f.status]}</Badge>,
    },
    {
      key: 'assignee',
      header: 'Assignee',
      render: (f) => f.assigneeName ?? <span className="text-muted-foreground">Unassigned</span>,
    },
    {
      key: 'actions',
      header: '',
      hideable: false,
      render: (f) => (
        <span className="flex items-center justify-end gap-2">
          {f.comments > 0 && (
            <span
              className="inline-flex items-center gap-1 text-[11px] text-muted-foreground"
              title={`${f.comments} comment(s)`}
            >
              <MessageSquare className="size-3" aria-hidden="true" />
              {f.comments}
            </span>
          )}
          <RowButton
            onClick={() => onOpen(f)}
            aria-label={`Investigate ${f.reference}`}
            title="Investigate"
          >
            <Eye className="size-3.5" aria-hidden="true" />
          </RowButton>
        </span>
      ),
    },
  ]
}
