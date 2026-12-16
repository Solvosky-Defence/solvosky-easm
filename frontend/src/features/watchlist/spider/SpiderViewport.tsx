import { Maximize2, Minimize2, RotateCcw, ZoomIn, ZoomOut } from 'lucide-react'
import { useEffect, useLayoutEffect, useRef, useState } from 'react'
import type { ReactNode } from 'react'
import { cn } from '../../../lib/cn'
import { useDragPan } from './use-drag-pan'
import { keepCentre, nextZoom, ZOOM_STEPS } from './zoom'

/** The map never gets narrower than this at 100%, so its text stays readable. */
const BASE_WIDTH = 1080

/**
 * The frame of the SpiderMap: as tall as the map (every row shown, no inner scroll box), zoom in and out (keeping
 * the middle in view), drag to move around when zoomed, and a full-screen mode for large organisations. No
 * scrollbars are drawn; dragging moves the map. The status line sits in its bottom-left corner.
 */
export function SpiderViewport({ children, status }: { children: ReactNode; status?: ReactNode }) {
  const frame = useRef<HTMLDivElement>(null)
  const viewport = useRef<HTMLDivElement>(null)
  const [zoom, setZoom] = useState(1)
  const [full, setFull] = useState(false)
  const previous = useRef(1)
  const pan = useDragPan(viewport)

  // Keep the same point in the middle of the view when the zoom changes.
  useLayoutEffect(() => {
    const el = viewport.current
    const from = previous.current
    previous.current = zoom
    if (!el || from === zoom) return
    el.scrollLeft = keepCentre(el.scrollLeft, el.clientWidth, from, zoom)
    el.scrollTop = keepCentre(el.scrollTop, el.clientHeight, from, zoom)
  }, [zoom])

  useEffect(() => {
    const onChange = () => setFull(document.fullscreenElement === frame.current)
    document.addEventListener('fullscreenchange', onChange)
    return () => document.removeEventListener('fullscreenchange', onChange)
  }, [])

  const toggleFull = () => {
    if (document.fullscreenElement) void document.exitFullscreen?.()
    else void frame.current?.requestFullscreen?.()
  }

  const button =
    'grid size-8 place-items-center rounded-md text-muted-foreground transition-colors hover:bg-accent hover:text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring disabled:opacity-40'

  return (
    <div
      ref={frame}
      className={cn(
        'relative rounded-xl border border-border bg-surface-2/40',
        full && 'flex flex-col bg-card p-3',
      )}
    >
      <div
        ref={viewport}
        className={cn(
          'no-scrollbar cursor-grab select-none p-2 active:cursor-grabbing',
          // The map grows to show every row (the page scrolls); zoomed in, it is moved by dragging.
          full ? 'min-h-0 flex-1 overflow-auto' : 'overflow-x-auto overflow-y-hidden',
        )}
        {...pan}
      >
        <div style={{ width: `${zoom * 100}%`, minWidth: BASE_WIDTH * zoom }}>{children}</div>
      </div>

      <div
        role="toolbar"
        aria-label="Map view"
        className="absolute right-3 top-3 flex items-center gap-0.5 rounded-lg border border-border bg-card/90 p-0.5 shadow-sm backdrop-blur"
      >
        <button
          type="button"
          className={button}
          aria-label="Zoom out"
          disabled={zoom <= ZOOM_STEPS[0]}
          onClick={() => setZoom((z) => nextZoom(z, -1))}
        >
          <ZoomOut className="size-4" aria-hidden="true" />
        </button>
        <span className="w-11 text-center text-[11.5px] tabular-nums text-muted-foreground">
          {Math.round(zoom * 100)}%
        </span>
        <button
          type="button"
          className={button}
          aria-label="Zoom in"
          disabled={zoom >= ZOOM_STEPS.at(-1)!}
          onClick={() => setZoom((z) => nextZoom(z, 1))}
        >
          <ZoomIn className="size-4" aria-hidden="true" />
        </button>
        <button
          type="button"
          className={button}
          aria-label="Reset zoom"
          disabled={zoom === 1}
          onClick={() => setZoom(1)}
        >
          <RotateCcw className="size-4" aria-hidden="true" />
        </button>
        <button
          type="button"
          className={button}
          aria-label={full ? 'Exit full screen' : 'Full screen'}
          onClick={toggleFull}
        >
          {full ? (
            <Minimize2 className="size-4" aria-hidden="true" />
          ) : (
            <Maximize2 className="size-4" aria-hidden="true" />
          )}
        </button>
      </div>

      {status && <div className="absolute bottom-3 left-3">{status}</div>}
    </div>
  )
}
