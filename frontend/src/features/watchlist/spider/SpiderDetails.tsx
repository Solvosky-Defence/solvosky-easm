import { ExternalLink } from 'lucide-react'
import { AlertChips } from '../AlertChips'
import type { AlertCounts } from '../api'
import type { SpiderNode } from './api'
import { detailFacts, kindText } from './layout'

/**
 * Facts about the deepest opened node (or the organisation when nothing is open): what it is, its open alerts, what
 * opening it shows, and a link to the identifier's full asset page.
 */
export function SpiderDetails({
  organization,
  alerts,
  identifiers,
  node,
  onOpenAsset,
}: {
  organization: string
  alerts: AlertCounts
  identifiers: number
  node: SpiderNode | undefined
  onOpenAsset: () => void
}) {
  if (!node) {
    return (
      <div className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-border bg-surface-2/40 px-4 py-3">
        <p className="text-[12.5px] text-muted-foreground">
          <b className="text-foreground">{organization}</b> has{' '}
          {identifiers.toLocaleString('en-IN')} identifiers. Click one to open the hosts found under
          it, a host to see its IP addresses, and an IP to see its network.
        </p>
        <AlertChips counts={alerts} />
      </div>
    )
  }

  const facts = detailFacts(node)

  return (
    <div
      role="status"
      className="panel-in flex flex-wrap items-center justify-between gap-3 rounded-xl border border-border bg-surface-2/40 px-4 py-3"
    >
      <div className="min-w-0">
        <p className="text-[11.5px] text-muted-foreground">{kindText(node)}</p>
        <p className="truncate font-mono text-[14px] font-semibold">{node.label}</p>
        {facts.length > 0 && (
          <p className="text-[11.5px] text-muted-foreground">{facts.join(' · ')}</p>
        )}
      </div>
      <div className="flex flex-wrap items-center gap-3">
        {node.kind !== 'asn' && <AlertChips counts={node.alerts} />}
        <button
          type="button"
          onClick={onOpenAsset}
          className="inline-flex items-center gap-1.5 rounded-lg border border-border px-3 py-1.5 text-[12.5px] font-medium transition-colors hover:bg-accent focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
        >
          <ExternalLink className="size-3.5" aria-hidden="true" />
          Open asset page
        </button>
      </div>
    </div>
  )
}
