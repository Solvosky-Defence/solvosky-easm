import { useEffect, useRef, useState } from 'react'
import type { ReactNode } from 'react'
import { cn } from '../../lib/cn'

/**
 * Small menu that opens under a round icon button (visible columns, filters) and closes on an outside
 * click or Esc. Used by the CPanel tables and the workspace module tables so both look the same.
 */
export function IconPopover({
  label,
  icon,
  badge,
  size = 'md',
  children,
}: {
  label: string
  icon: ReactNode
  /** Small counter on the button, e.g. the number of active filters. */
  badge?: number
  size?: 'sm' | 'md'
  children: ReactNode
}) {
  const [open, setOpen] = useState(false)
  const ref = useRef<HTMLDivElement>(null)

  useEffect(() => {
    if (!open) return undefined
    const onClick = (e: MouseEvent) => {
      if (!ref.current?.contains(e.target as Node)) setOpen(false)
    }
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'Escape') setOpen(false)
    }
    document.addEventListener('mousedown', onClick)
    document.addEventListener('keydown', onKey)
    return () => {
      document.removeEventListener('mousedown', onClick)
      document.removeEventListener('keydown', onKey)
    }
  }, [open])

  return (
    <div ref={ref} className="relative">
      <button
        type="button"
        aria-label={label}
        title={label}
        aria-expanded={open}
        onClick={() => setOpen((o) => !o)}
        className={cn(
          'grid shrink-0 place-items-center rounded-full border border-border bg-surface text-muted-foreground shadow-xs transition duration-150 hover:-translate-y-px hover:border-primary/40 hover:bg-primary/5 hover:text-primary hover:shadow-md focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/40 active:translate-y-0',
          size === 'sm' ? 'size-8' : 'size-10',
          open && 'border-primary/50 bg-primary/10 text-primary ring-4 ring-primary/10',
        )}
      >
        {icon}
      </button>
      {badge !== undefined && (
        <span className="badge-pop pointer-events-none absolute -right-1 -top-1 grid size-4 place-items-center rounded-full bg-primary text-[9px] font-bold text-primary-foreground ring-2 ring-card">
          {badge}
        </span>
      )}
      {open && (
        <div className="panel-in absolute right-0 z-30 mt-2 w-60 rounded-xl border border-border bg-popover p-2 text-popover-foreground shadow-2xl">
          {children}
        </div>
      )}
    </div>
  )
}
