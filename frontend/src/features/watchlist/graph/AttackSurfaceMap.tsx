import { Network } from 'lucide-react'
import { useState } from 'react'
import { useNavigate } from 'react-router'
import { EmptyState, ErrorState } from '../../../components/feedback/States'
import { Skeleton } from '../../../components/ui/Skeleton'
import { useWatchListGraph } from './api'
import { IdentifierRail } from './IdentifierRail'
import { RISK_COLOR, RISK_LABEL } from './layout'
import type { Risk } from './layout'
import { MapCanvas } from './MapCanvas'

const LEGEND: Risk[] = ['critical', 'high', 'medium', 'low', 'none']

/**
 * Attack-surface map of AssetScope: the riskiest assets on the left; the chosen one fans out to every subdomain,
 * public IP or linked host found under it, each coloured by its open alerts.
 */
export function AttackSurfaceMap() {
  const { data, isLoading, error, refetch } = useWatchListGraph()
  const [chosen, setChosen] = useState<string | null>(null)
  const navigate = useNavigate()

  const nodes = data?.identifiers ?? []
  const node = nodes.find((n) => n.id === chosen) ?? nodes[0]

  return (
    <section
      id="attack-surface-map"
      aria-label="Attack surface map"
      className="panel mb-5 scroll-mt-4 overflow-hidden"
    >
      <header className="flex flex-wrap items-center justify-between gap-3 border-b border-border px-5 py-4">
        <div className="flex items-center gap-3">
          <span className="grid size-9 place-items-center rounded-xl bg-cyan/12 text-cyan">
            <Network className="size-4.5" aria-hidden="true" />
          </span>
          <div>
            <h2 className="text-[15px] font-bold">Attack surface map</h2>
            <p className="text-xs text-muted-foreground">
              {data
                ? `${nodes.length.toLocaleString('en-IN')} of ${data.identifiersTotal.toLocaleString('en-IN')} assets, riskiest first. Select an asset to see what was found under it.`
                : 'What was found under each asset, coloured by open alerts.'}
            </p>
          </div>
        </div>
        <ul
          className="flex flex-wrap gap-3 text-[11.5px] text-muted-foreground"
          aria-label="Legend"
        >
          {LEGEND.map((r) => (
            <li key={r} className="flex items-center gap-1.5">
              <span className="size-2 rounded-full" style={{ background: RISK_COLOR[r] }} />
              {RISK_LABEL[r]}
            </li>
          ))}
        </ul>
      </header>

      {isLoading ? (
        <div role="status" className="grid gap-4 p-5 lg:grid-cols-[260px_1fr]">
          <span className="sr-only">Loading the attack surface map…</span>
          <div className="space-y-2">
            {[0, 1, 2, 3].map((i) => (
              <Skeleton key={i} className="h-16 w-full" />
            ))}
          </div>
          <Skeleton className="h-80 w-full" />
        </div>
      ) : error ? (
        <ErrorState error={error} onRetry={() => void refetch()} />
      ) : !node ? (
        <EmptyState
          title="No assets yet"
          description="Assets appear here once SolvoSky adds them."
        />
      ) : (
        <div className="grid gap-4 p-5 lg:grid-cols-[260px_1fr]">
          <IdentifierRail nodes={nodes} selected={node.id} onSelect={setChosen} />
          <div className="min-w-0 rounded-xl border border-border bg-surface-2/40 p-2">
            <MapCanvas
              key={node.id}
              node={node}
              onOpen={(id) => navigate(`/app/ops/watch-list/${encodeURIComponent(id)}`)}
            />
          </div>
        </div>
      )}
    </section>
  )
}
