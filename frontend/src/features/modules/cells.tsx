import { Check, EyeOff, Lock, MessageSquare, X } from 'lucide-react'
import { Badge, severityTone } from '../../components/ui/Badge'
import { cn } from '../../lib/cn'
import { FINDING_STATUSES } from './types'
import type { CellKind, FindingStatus, ResultRow } from './types'

// One renderer per cell kind, so the same data always looks the same in every module (SRS FR-UI-06).
// Values are rendered as React text – never as HTML.

const statusStyles: Record<FindingStatus, string> = {
  Open: 'border-critical/40 bg-critical/12 text-critical',
  Fixed: 'border-emerald/40 bg-emerald/12 text-emerald',
  'Accept Risk': 'border-amber/40 bg-amber/12 text-amber',
  'False Positive': 'border-info/40 bg-info/12 text-info',
}

export function StatusSelect({
  value,
  onChange,
  label,
  disabled,
}: {
  value: FindingStatus
  onChange: (status: FindingStatus) => void
  label: string
  disabled?: boolean
}) {
  return (
    <select
      aria-label={label}
      value={value}
      disabled={disabled}
      onChange={(event) => onChange(event.target.value as FindingStatus)}
      className={cn(
        'h-7 cursor-pointer rounded-md border px-1.5 text-[11px] font-semibold disabled:cursor-not-allowed',
        statusStyles[value],
      )}
    >
      {FINDING_STATUSES.map((status) => (
        <option key={status} value={status} className="bg-popover text-popover-foreground">
          {status}
        </option>
      ))}
    </select>
  )
}

function asText(value: unknown): string {
  if (Array.isArray(value)) return value.join(', ')
  if (value === undefined || value === null || value === '') return '—'
  return String(value)
}

function gradeClass(grade: string): string {
  if (grade.startsWith('A')) return 'border-emerald/40 bg-emerald/12 text-emerald'
  if (grade.startsWith('B')) return 'border-low/40 bg-low/12 text-low'
  if (grade.startsWith('C')) return 'border-amber/40 bg-amber/12 text-amber'
  return 'border-critical/40 bg-critical/12 text-critical'
}

function daysClass(days: number): string {
  if (days < 0) return 'text-critical'
  if (days < 30) return 'text-high'
  if (days < 90) return 'text-amber'
  return 'text-emerald'
}

export function Cell({
  kind,
  value,
  row,
  onStatusChange,
  onOpen,
  readOnly,
}: {
  kind: CellKind
  value: unknown
  row: ResultRow
  onStatusChange: (status: FindingStatus) => void
  onOpen: () => void
  readOnly: boolean
}) {
  const text = asText(value)

  switch (kind) {
    case 'id':
      return <span className="font-mono text-[11px] text-cyan">{text}</span>
    case 'mono':
      return <span className="font-mono text-[11px]">{text}</span>
    case 'monoStrong':
      return <span className="font-mono text-[11px] font-bold">{text}</span>
    case 'domain':
      return <span className="font-mono text-[11px] font-medium">{text}</span>
    case 'muted':
      return <span className="text-muted-foreground">{text}</span>
    case 'longText':
      return (
        <span className="line-clamp-2 max-w-[22rem] text-muted-foreground" title={text}>
          {text}
        </span>
      )
    case 'date':
      return (
        <span className="whitespace-nowrap font-mono text-[11px] text-muted-foreground">
          {text}
        </span>
      )
    case 'severity':
      return (
        <Badge tone={severityTone(row.severity)} dot>
          {row.severity}
        </Badge>
      )
    case 'status':
      return (
        <StatusSelect
          value={row.status}
          onChange={onStatusChange}
          label={`Status of ${row.id}`}
          disabled={readOnly}
        />
      )
    case 'score': {
      const score = Math.max(0, Math.min(100, Number(value) || 0))
      const color =
        score >= 70 ? 'var(--emerald)' : score >= 40 ? 'var(--amber)' : 'var(--critical)'
      return (
        <span className="flex min-w-28 items-center gap-2">
          <span className="h-1.5 flex-1 overflow-hidden rounded-full bg-surface-2">
            <span
              className="block h-full rounded-full"
              style={{ width: `${score}%`, background: color }}
            />
          </span>
          <span className="font-mono text-[11px] tabular-nums">{score}/100</span>
        </span>
      )
    }
    case 'tags': {
      const tags = Array.isArray(value) ? value : text === '—' ? [] : [text]
      return (
        <span className="flex flex-wrap gap-1">
          {tags.map((tag) => (
            <span
              key={tag}
              className="rounded border border-border bg-surface-2 px-1.5 py-0.5 text-[10px] text-muted-foreground"
            >
              {tag}
            </span>
          ))}
        </span>
      )
    }
    case 'masked':
      return (
        <span className="inline-flex items-center gap-1.5 font-mono text-[11px]">
          <span>{text}</span>
          <span title="Masked – reveal needs permission (SRS FR-SEC)" aria-label="Masked value">
            <EyeOff className="size-3 text-muted-foreground" aria-hidden="true" />
          </span>
        </span>
      )
    case 'grade':
      return (
        <span
          className={cn(
            'inline-grid h-6 min-w-6 place-items-center rounded-md border px-1 font-mono text-[11px] font-bold',
            gradeClass(text),
          )}
        >
          {text}
        </span>
      )
    case 'days': {
      const days = Number(value)
      return (
        <span className={cn('font-mono text-[11px] font-semibold tabular-nums', daysClass(days))}>
          {Number.isNaN(days) ? text : days < 0 ? `Expired ${Math.abs(days)}d ago` : `${days} days`}
        </span>
      )
    }
    case 'blacklist': {
      const hits = Number(value) || 0
      return hits === 0 ? (
        <span className="inline-flex items-center gap-1 text-emerald">
          <Check className="size-3.5" aria-hidden="true" /> Clean
        </span>
      ) : (
        <span className="inline-flex items-center gap-1 text-critical">
          <X className="size-3.5" aria-hidden="true" /> {hits} detected
        </span>
      )
    }
    case 'ssl': {
      const secure = text === 'Secure'
      return (
        <span
          className={cn(
            'inline-flex items-center gap-1',
            secure ? 'text-emerald' : 'text-critical',
          )}
        >
          <Lock className="size-3.5" aria-hidden="true" />
          {text}
        </span>
      )
    }
    case 'record':
      return (
        <code
          className="block max-w-[26rem] truncate rounded-md border border-border bg-surface-2 px-2 py-1 font-mono text-[11px]"
          title={text}
        >
          {text}
        </code>
      )
    case 'actions':
      return (
        <button
          type="button"
          onClick={onOpen}
          aria-label={`Comments and history for ${row.id}`}
          className="grid size-7 place-items-center rounded-md text-muted-foreground hover:bg-accent hover:text-foreground"
        >
          <MessageSquare className="size-3.5" aria-hidden="true" />
        </button>
      )
    case 'text':
    default:
      return <span>{text}</span>
  }
}
