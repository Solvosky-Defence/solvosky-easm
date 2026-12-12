import { CircleCheck, CirclePause, Hourglass, Loader, TriangleAlert } from 'lucide-react'
import type { LucideIcon } from 'lucide-react'
import { ChipPopover } from '../../components/ui/Popover'
import { cn } from '../../lib/cn'
import type { ScanningStatus } from './api'
import { formatDateTime } from './format'
import { queueState } from './scan-queue'
import type { QueueTone } from './scan-queue'

const LOOK: Record<QueueTone, { icon: LucideIcon; chip: string; accent: string }> = {
  paused: {
    icon: CirclePause,
    chip: 'border-border bg-surface-2 text-muted-foreground',
    accent: 'text-muted-foreground',
  },
  idle: {
    icon: CircleCheck,
    chip: 'border-emerald/35 bg-emerald/10 text-emerald',
    accent: 'text-emerald',
  },
  running: {
    icon: Loader,
    chip: 'border-cyan/35 bg-cyan/10 text-cyan',
    accent: 'text-cyan',
  },
  starting: {
    icon: Hourglass,
    chip: 'border-cyan/35 bg-cyan/10 text-cyan',
    accent: 'text-cyan',
  },
  stalled: {
    icon: TriangleAlert,
    chip: 'border-amber/45 bg-amber/12 text-amber',
    accent: 'text-amber',
  },
}

/**
 * Scans page header: the scan line at a glance (running, waiting, or not starting) as a chip that opens a short
 * explanation in plain words. Replaces the old full-width warning with its technical start-up instructions.
 */
export function ScanQueueStatus({ status }: { status: ScanningStatus }) {
  const state = queueState(status)
  const look = LOOK[state.tone]
  const Icon = look.icon

  return (
    <ChipPopover
      label={`Scan line: ${state.title}`}
      attention={state.tone === 'stalled'}
      className={look.chip}
      trigger={
        <>
          <Icon
            className={cn(
              'size-3.5',
              state.tone === 'running' && 'animate-spin motion-reduce:animate-none',
            )}
            aria-hidden="true"
          />
          {state.label}
        </>
      }
    >
      <div className="space-y-3 p-1">
        <div className="flex items-start gap-2.5">
          <span
            className={cn(
              'mt-0.5 grid size-7 shrink-0 place-items-center rounded-full bg-current/10',
              look.accent,
            )}
          >
            <Icon className="size-4" aria-hidden="true" />
          </span>
          <div>
            <p className="text-[13px] font-semibold text-foreground">{state.title}</p>
            <p className="mt-1 text-[12px] leading-relaxed text-muted-foreground">
              {state.message}
            </p>
          </div>
        </div>

        <dl className="grid grid-cols-2 gap-2 border-t border-border pt-3 text-[12px]">
          <Fact label="Running now" value={String(status.running)} />
          <Fact label="Waiting in line" value={String(status.queued)} />
          {status.queued > 0 && status.oldestWaitingSince && (
            <Fact label="Waiting since" value={formatDateTime(status.oldestWaitingSince)} wide />
          )}
          <Fact label="Manual scans" value={`${status.dailyManualLimit} per module per day`} wide />
        </dl>

        {state.tone === 'stalled' && import.meta.env.DEV && (
          <p className="rounded-lg bg-surface-2 px-2.5 py-2 text-[11px] text-muted-foreground">
            Local development: start the Worker with{' '}
            <code className="font-mono">dotnet run --project src\SolvoSky.Easm.Worker</code> and
            check <code className="font-mono">logs/worker-*.log</code>.
          </p>
        )}
      </div>
    </ChipPopover>
  )
}

function Fact({ label, value, wide }: { label: string; value: string; wide?: boolean }) {
  return (
    <div className={cn('rounded-lg bg-surface-2 px-2.5 py-1.5', wide && 'col-span-2')}>
      <dt className="text-[10.5px] text-muted-foreground">{label}</dt>
      <dd className="font-semibold text-foreground">{value}</dd>
    </div>
  )
}
