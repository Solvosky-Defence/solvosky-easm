import { MoreVertical } from 'lucide-react'
import { createPortal } from 'react-dom'
import { cn } from '../../lib/cn'
import { useAnchoredMenu } from './use-anchored-menu'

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

/**
 * ⋮ button of a table row. The menu is drawn above the page so the table's scroll area never clips it; it opens
 * under the button, or above it near the bottom of the screen, and closes on a choice, an outside click, Esc,
 * scrolling or resizing. Arrow keys move between the items.
 */
export function RowMenu({ label, items }: { label: string; items: RowMenuItem[] }) {
  const menu = useAnchoredMenu(WIDTH)

  return (
    <>
      <button
        ref={menu.button}
        type="button"
        aria-label={label}
        title={label}
        aria-haspopup="menu"
        aria-expanded={menu.open}
        onClick={menu.toggle}
        className={cn(
          'grid size-8 shrink-0 place-items-center rounded-full border border-border bg-surface text-muted-foreground shadow-xs transition hover:border-primary/40 hover:bg-primary/5 hover:text-primary focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/40',
          menu.open && 'border-primary/50 bg-primary/10 text-primary ring-4 ring-primary/10',
        )}
      >
        <MoreVertical className="size-4" aria-hidden="true" />
      </button>
      {menu.open &&
        createPortal(
          <div
            ref={menu.menu}
            role="menu"
            aria-label={label}
            onKeyDown={menu.onMenuKey}
            style={menu.style}
            className={cn(
              'fixed z-50 rounded-xl border border-border bg-popover p-1.5 text-popover-foreground shadow-2xl',
              !menu.placed && 'invisible',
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
                  menu.close(true)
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
