import { CheckCircle2, PlusCircle, Radar, Sparkles } from 'lucide-react'
import type { LucideIcon } from 'lucide-react'
import { EmptyState, ErrorState } from '../../../components/feedback/States'
import { Skeleton } from '../../../components/ui/Skeleton'
import { cn } from '../../../lib/cn'
import { formatDateTime } from '../../admin/format'
import { useAssetHistory } from './api'
import type { AssetEvent } from './api'

const KINDS: Record<AssetEvent['kind'], { icon: LucideIcon; tone: string }> = {
  added: { icon: PlusCircle, tone: 'text-primary' },
  verified: { icon: CheckCircle2, tone: 'text-emerald' },
  scan: { icon: Radar, tone: 'text-cyan' },
  discovered: { icon: Sparkles, tone: 'text-violet' },
}

/** Tone of a scan line: failed scans in red, partial in amber. */
function scanTone(event: AssetEvent): string | undefined {
  if (event.status === 'Failed') return 'text-critical'
  if (event.status === 'Partial') return 'text-amber'
  return undefined
}

/** Timeline of the asset: added, verified, scans and new subdomains found (newest first). */
export function HistoryTab({ id }: { id: string }) {
  const { data, isLoading, error, refetch } = useAssetHistory(id)

  if (isLoading) {
    return (
      <div className="panel space-y-3 p-4" role="status">
        <span className="sr-only">Loading history…</span>
        {[0, 1, 2].map((i) => (
          <Skeleton key={i} className="h-10 w-full" />
        ))}
      </div>
    )
  }
  if (error) return <ErrorState error={error} onRetry={() => void refetch()} />
  if (!data || data.length === 0) return <EmptyState title="No history yet" />

  return (
    <section className="panel p-4" aria-label="History">
      <ol className="relative space-y-4 border-l border-border pl-6">
        {data.map((e, i) => {
          const kind = KINDS[e.kind]
          return (
            <li key={`${e.at}-${i}`} className="relative">
              <kind.icon
                className={cn(
                  'absolute -left-[33px] top-0.5 size-4 bg-card',
                  kind.tone,
                  scanTone(e),
                )}
                aria-hidden="true"
              />
              <p className={cn('text-[13px] font-medium', scanTone(e))}>{e.text}</p>
              <p className="text-[11.5px] text-muted-foreground">{formatDateTime(e.at)}</p>
            </li>
          )
        })}
      </ol>
    </section>
  )
}
