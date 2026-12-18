import { Network } from 'lucide-react'
import { useRef } from 'react'
import { useNavigate } from 'react-router'
import { EmptyState, ErrorState } from '../../../components/feedback/States'
import { Skeleton } from '../../../components/ui/Skeleton'
import { prefersReducedMotion } from '../../dashboard/use-count-up'
import { RISK_COLOR, RISK_LABEL } from '../graph/layout'
import type { Risk } from '../graph/layout'
import { SpiderCanvas } from './SpiderCanvas'
import { SpiderDetails } from './SpiderDetails'
import { SpiderStatusLine } from './SpiderStatusLine'
import { SpiderToolbar } from './SpiderToolbar'
import { SpiderViewport } from './SpiderViewport'
import { useRoundClock } from './use-round-clock'
import { useSpiderMap } from './use-spider-map'

const LEGEND: Risk[] = ['critical', 'high', 'medium', 'low', 'none']

/**
 * SpiderMap of AssetScope: the organisation's identifiers around it, and a drill-down web from any identifier to
 * the hosts found under it, from a host to its public IPs, and from an IP to its network (ASN). Everything comes
 * from the latest scans and refreshes while the map is open; each opened identifier's branch loads when opened.
 */
export function SpiderMap({
  canExport = false,
  headerTarget,
}: {
  canExport?: boolean
  /** Page header row where search and export are shown (see SpiderToolbar). */
  headerTarget?: HTMLElement | null
}) {
  const map = useSpiderMap()
  const svgRef = useRef<SVGSVGElement>(null)
  const navigate = useNavigate()
  const fraction = useRoundClock(svgRef, map.round.seconds, map.motion && !prefersReducedMotion())
  const { root } = map

  const openAsset = () => {
    if (map.path[0]) navigate(`/app/ops/watch-list/${encodeURIComponent(map.path[0])}`)
  }

  return (
    <section aria-label="SpiderMap" className="panel overflow-hidden">
      <header className="flex flex-wrap items-center justify-between gap-3 border-b border-border px-5 py-4">
        <div className="flex items-center gap-3">
          <span className="grid size-9 place-items-center rounded-xl bg-cyan/12 text-cyan">
            <Network className="size-4.5" aria-hidden="true" />
          </span>
          <div>
            <h2 className="text-[15px] font-bold">Identifier web</h2>
            <p className="text-xs text-muted-foreground">
              Identifier → hosts → IP addresses → network. Colours show the highest open alert.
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

      {root.isLoading ? (
        <div role="status" className="space-y-3 p-5">
          <span className="sr-only">Loading the SpiderMap…</span>
          <Skeleton className="h-12 w-full" />
          <Skeleton className="h-96 w-full" />
        </div>
      ) : root.error ? (
        <ErrorState error={root.error} onRetry={() => void root.refetch()} />
      ) : map.all.length === 0 ? (
        <EmptyState
          title="No identifiers yet"
          description="Identifiers appear here once SolvoSky adds them to your Asset Radar."
        />
      ) : (
        <div className="space-y-3 p-5">
          <SpiderToolbar
            organization={map.organization}
            chain={map.chain}
            onJump={map.jump}
            search={map.search}
            onSearch={map.changeSearch}
            urgent={map.urgent}
            onUrgent={map.setUrgent}
            motion={map.motion}
            onMotion={map.setMotion}
            canExport={canExport}
            svgRef={svgRef}
            headerTarget={headerTarget}
          />

          <SpiderDetails
            organization={map.organization}
            alerts={map.alerts}
            identifiers={map.all.length}
            node={map.chain.at(-1)}
            onOpenAsset={openAsset}
          />

          {map.identifiers.length === 0 ? (
            <EmptyState
              title="No identifiers match"
              description={
                map.urgent
                  ? 'No identifier has critical or high alerts. Turn off "Critical & High only" to see all.'
                  : 'Try another name or type, or clear the search.'
              }
            />
          ) : (
            <SpiderViewport
              status={
                <SpiderStatusLine
                  round={map.round}
                  targets={map.scene.patrol?.targets ?? []}
                  fraction={fraction}
                  organization={map.organization}
                  motion={map.motion}
                  updatedAt={root.dataUpdatedAt}
                />
              }
            >
              <SpiderCanvas
                svgRef={svgRef}
                organization={map.organization}
                alerts={map.alerts}
                identifiersTotal={map.all.length}
                scene={map.scene}
                webs={map.webs}
                round={map.round}
                path={map.path}
                pending={map.pending}
                fresh={map.fresh}
                motion={map.motion}
                onToggle={map.toggle}
                onMore={map.more}
                onOpenAsset={openAsset}
                onReset={() => map.jump(0)}
              />
            </SpiderViewport>
          )}
        </div>
      )}
    </section>
  )
}
