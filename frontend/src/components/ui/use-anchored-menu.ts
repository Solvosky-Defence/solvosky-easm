import { useCallback, useEffect, useLayoutEffect, useRef, useState } from 'react'
import type { KeyboardEvent as ReactKeyboardEvent } from 'react'

const GAP = 6

/**
 * Open state and position of a menu drawn above the page (portal, fixed position) under its button, so a table's
 * scroll area or a panel's `overflow-hidden` never clips it. It opens below the button, or above it near the bottom
 * of the screen, lined up with the button's right edge. Closes on an outside click, Esc (focus back on the button),
 * scrolling or resizing; arrow keys move between the enabled menu items.
 */
export function useAnchoredMenu(width: number) {
  const [open, setOpen] = useState(false)
  const [pos, setPos] = useState<{ top: number; left: number } | null>(null)
  const button = useRef<HTMLButtonElement>(null)
  const menu = useRef<HTMLDivElement>(null)

  const close = useCallback((refocus = false) => {
    setOpen(false)
    setPos(null)
    if (refocus) button.current?.focus()
  }, [])

  useLayoutEffect(() => {
    if (!open || !button.current) return
    const b = button.current.getBoundingClientRect()
    const height = menu.current?.offsetHeight ?? 0
    const below = b.bottom + GAP + height <= window.innerHeight
    setPos({
      top: below ? b.bottom + GAP : Math.max(GAP, b.top - GAP - height),
      left: Math.max(GAP, Math.min(b.right - width, window.innerWidth - width - GAP)),
    })
  }, [open, width])

  useEffect(() => {
    if (!open) return undefined
    menu.current?.querySelector<HTMLButtonElement>('[role="menuitem"]:not(:disabled)')?.focus()
    const onDown = (e: MouseEvent) => {
      const t = e.target as Node
      if (!menu.current?.contains(t) && !button.current?.contains(t)) close()
    }
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'Escape') close(true)
    }
    const onMove = () => close()
    document.addEventListener('mousedown', onDown)
    document.addEventListener('keydown', onKey)
    window.addEventListener('scroll', onMove, true)
    window.addEventListener('resize', onMove)
    return () => {
      document.removeEventListener('mousedown', onDown)
      document.removeEventListener('keydown', onKey)
      window.removeEventListener('scroll', onMove, true)
      window.removeEventListener('resize', onMove)
    }
  }, [open, close])

  function onMenuKey(e: ReactKeyboardEvent<HTMLDivElement>) {
    if (e.key !== 'ArrowDown' && e.key !== 'ArrowUp') return
    e.preventDefault()
    const enabled = [
      ...(menu.current?.querySelectorAll<HTMLButtonElement>('[role="menuitem"]:not(:disabled)') ??
        []),
    ]
    const at = enabled.indexOf(document.activeElement as HTMLButtonElement)
    const next = e.key === 'ArrowDown' ? at + 1 : at - 1
    enabled[(next + enabled.length) % enabled.length]?.focus()
  }

  return {
    open,
    toggle: () => (open ? close() : setOpen(true)),
    close,
    button,
    menu,
    onMenuKey,
    /** Style of the menu: hidden until measured, then placed next to the button. */
    style: { top: pos?.top ?? 0, left: pos?.left ?? 0, width },
    placed: pos !== null,
  }
}
