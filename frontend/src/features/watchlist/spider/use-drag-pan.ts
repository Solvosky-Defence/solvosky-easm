import { useRef } from 'react'
import type { MouseEvent, PointerEvent, RefObject } from 'react'

/** The pointer must move this far before a press becomes a drag (so clicks on nodes still work). */
const DRAG_THRESHOLD = 4

/**
 * Drag the map with the mouse or a finger to move around it (scrolls the viewport). A press that turns into a drag
 * does not also click whatever it started on.
 */
export function useDragPan(viewport: RefObject<HTMLDivElement | null>) {
  const start = useRef<{ x: number; y: number; left: number; top: number } | null>(null)
  const dragging = useRef(false)

  return {
    onPointerDown(e: PointerEvent<HTMLDivElement>) {
      if (e.button !== 0 || !viewport.current) return
      start.current = {
        x: e.clientX,
        y: e.clientY,
        left: viewport.current.scrollLeft,
        top: viewport.current.scrollTop,
      }
      dragging.current = false
    },
    onPointerMove(e: PointerEvent<HTMLDivElement>) {
      const from = start.current
      const el = viewport.current
      if (!from || !el) return
      const dx = e.clientX - from.x
      const dy = e.clientY - from.y
      if (!dragging.current && Math.hypot(dx, dy) < DRAG_THRESHOLD) return
      if (!dragging.current) {
        dragging.current = true
        el.setPointerCapture?.(e.pointerId)
      }
      el.scrollLeft = from.left - dx
      el.scrollTop = from.top - dy
    },
    onPointerUp(e: PointerEvent<HTMLDivElement>) {
      start.current = null
      viewport.current?.releasePointerCapture?.(e.pointerId)
    },
    onClickCapture(e: MouseEvent<HTMLDivElement>) {
      if (dragging.current) {
        e.stopPropagation()
        e.preventDefault()
        dragging.current = false
      }
    },
  }
}
