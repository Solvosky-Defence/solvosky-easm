import { MoreVertical } from 'lucide-react'
import { useCallback, useEffect, useLayoutEffect, useRef, useState } from 'react'
import type { KeyboardEvent as ReactKeyboardEvent } from 'react'
import { createPortal } from 'react-dom'
import { cn } from '../../lib/cn'

export interface RowMenuItem {
  key: string
  label: string
  onSelect: () => void
  /** Red text, for actions such as Suspend. */
  danger?: boolean
  /** Shown but not clickable; `hint` explains why. */
  disabled?: boolean
  hint?: string
}

const WIDTH = 224
const GAP = 6

/**
 * ⋮ button of a table row. The menu is drawn above the page (portal, fixed position) so the table's scroll area
 * never clips it; it opens under the button, or above it near the bottom of the screen. It closes on a choice,
 * an outside click, Esc, scrolling or resizing. Arrow keys move between the items.
 */
export function RowMenu({ label, items }: { label: string; items: RowMenuItem[] }) {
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
      left: Math.max(GAP, Math.min(b.right - WIDTH, window.innerWidth - WIDTH - GAP)),
    })
  }, [open])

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

  return (
    <>
      <button
        ref={button}
        type="button"
        aria-label={label}
        title={label}
        aria-haspopup="menu"
        aria-expanded={open}
        onClick={() => (open ? close() : setOpen(true))}
        className={cn(
          'grid size-8 shrink-0 place-items-center rounded-full border border-border bg-surface text-muted-foreground shadow-xs transition hover:border-primary/40 hover:bg-primary/5 hover:text-primary focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/40',
          open && 'border-primary/50 bg-primary/10 text-primary ring-4 ring-primary/10',
        )}
      >
        <MoreVertical className="size-4" aria-hidden="true" />
      </button>
      {open &&
        createPortal(
          <div
            ref={menu}
            role="menu"
            aria-label={label}
            onKeyDown={onMenuKey}
            style={{ top: pos?.top ?? 0, left: pos?.left ?? 0, width: WIDTH }}
            className={cn(
              'fixed z-50 rounded-xl border border-border bg-popover p-1.5 text-popover-foreground shadow-2xl',
              !pos && 'invisible',
            )}
          >
            {items.map((item) => (
              <button
                key={item.key}
                type="button"
                role="menuitem"
                disabled={item.disabled}
                title={item.disabled ? item.hint : undefined}
                onClick={() => {
                  close(true)
                  item.onSelect()
                }}
                className={cn(
                  'block w-full rounded-md px-3 py-2 text-left text-[13px] hover:bg-accent focus-visible:bg-accent focus-visible:outline-none disabled:cursor-not-allowed disabled:opacity-50 disabled:hover:bg-transparent',
                  item.danger && 'text-critical',
                )}
              >
                {item.label}
                {item.disabled && item.hint && (
                  <span className="mt-0.5 block text-[11px] text-muted-foreground">
                    {item.hint}
                  </span>
                )}
              </button>
            ))}
          </div>,
          document.body,
        )}
    </>
  )
}
