import { Pause, Search, ShieldAlert } from 'lucide-react'
import type { RefObject } from 'react'
import type { SpiderNode } from './api'
import { SpiderExportButtons } from './SpiderExportButtons'
import { SpiderTrail } from './SpiderTrail'
import { ToolbarToggle } from './ToolbarToggle'

/**
 * Above the map: the opened path, search, "Critical and High only", the animation switch, and (for users who may
 * create reports) export as PNG or PDF.
 */
export function SpiderToolbar({
  organization,
  chain,
  onJump,
  search,
  onSearch,
  urgent,
  onUrgent,
  motion,
  onMotion,
  canExport,
  svgRef,
}: {
  organization: string
  chain: SpiderNode[]
  onJump: (depth: number) => void
  search: string
  onSearch: (text: string) => void
  urgent: boolean
  onUrgent: (on: boolean) => void
  motion: boolean
  onMotion: (on: boolean) => void
  canExport: boolean
  svgRef: RefObject<SVGSVGElement | null>
}) {
  return (
    <div className="space-y-3">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <SpiderTrail organization={organization} chain={chain} onJump={onJump} />
        <label className="relative block w-full max-w-xs">
          <span className="sr-only">Search identifiers</span>
          <Search
            className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground"
            aria-hidden="true"
          />
          <input
            type="search"
            value={search}
            onChange={(e) => onSearch(e.target.value)}
            placeholder="Search identifiers"
            className="h-9 w-full rounded-lg border border-border bg-card pl-9 pr-3 text-[13px] outline-none focus-visible:ring-2 focus-visible:ring-ring"
          />
        </label>
      </div>
      <div className="flex flex-wrap items-center gap-2">
        <ToolbarToggle
          label="Critical & High only"
          icon={ShieldAlert}
          pressed={urgent}
          onChange={onUrgent}
        />
        <ToolbarToggle
          label="Background animation"
          icon={Pause}
          pressed={motion}
          onChange={onMotion}
        />
        {canExport && (
          <div className="ml-auto">
            <SpiderExportButtons svgRef={svgRef} organization={organization} />
          </div>
        )}
      </div>
    </div>
  )
}
