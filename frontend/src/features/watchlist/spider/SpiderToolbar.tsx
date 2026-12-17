import { Pause, Search, ShieldAlert } from 'lucide-react'
import type { RefObject } from 'react'
import { createPortal } from 'react-dom'
import type { SpiderNode } from './api'
import { SpiderExportButtons } from './SpiderExportButtons'
import { SpiderTrail } from './SpiderTrail'
import { ToolbarToggle } from './ToolbarToggle'

/**
 * Above the map: the opened path, "Critical and High only" and the animation switch. Search and (for users who may
 * create reports) export as PNG or PDF go to `headerTarget` – the page header row – when given, else above the map.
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
  headerTarget,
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
  /** Page header row next to the title; null until it is mounted. Undefined = keep search and export in the panel. */
  headerTarget?: HTMLElement | null
}) {
  const searchBox = (
    <label className="relative block w-full sm:w-64">
      <span className="sr-only">Search identifiers</span>
      <Search
        className="pointer-events-none absolute left-3.5 top-1/2 size-4 -translate-y-1/2 text-muted-foreground"
        aria-hidden="true"
      />
      <input
        type="search"
        value={search}
        onChange={(e) => onSearch(e.target.value)}
        placeholder="Search identifiers"
        className="h-10 w-full rounded-full border border-input bg-surface pl-10 pr-4 text-[13px] shadow-xs outline-none transition-[border-color,box-shadow] hover:border-primary/40 focus:border-primary focus:ring-4 focus:ring-primary/10"
      />
    </label>
  )
  const exportButtons = canExport && (
    <SpiderExportButtons svgRef={svgRef} organization={organization} />
  )
  const inHeader = headerTarget !== undefined

  return (
    <div className="space-y-3">
      {inHeader &&
        headerTarget &&
        createPortal(
          <>
            {searchBox}
            {exportButtons}
          </>,
          headerTarget,
        )}
      <div className="flex flex-wrap items-center justify-between gap-3">
        <SpiderTrail organization={organization} chain={chain} onJump={onJump} />
        {!inHeader && searchBox}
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
        {!inHeader && exportButtons && <div className="ml-auto">{exportButtons}</div>}
      </div>
    </div>
  )
}
