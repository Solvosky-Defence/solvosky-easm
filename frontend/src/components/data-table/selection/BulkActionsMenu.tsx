import { ChevronDown, Download, ListChecks } from 'lucide-react'
import { createPortal } from 'react-dom'
import { cn } from '../../../lib/cn'
import { useAnchoredMenu } from '../../ui/use-anchored-menu'
import { MAX_SELECTED } from './use-row-selection'

export interface BulkAction {
  key: string
  label: string
  onSelect: () => void
}

const WIDTH = 232
const ITEM =
  'flex w-full items-center gap-2 rounded-md px-3 py-2 text-left text-[13px] hover:bg-accent focus-visible:bg-accent focus-visible:outline-none disabled:cursor-not-allowed disabled:opacity-50'

/**
 * "Bulk actions (n)" button shown while rows are ticked: change the status of the ticked rows, download a report of
 * just those rows, or clear the selection. Sections the user has no permission for are simply not passed.
 */
export function BulkActionsMenu({
  count,
  statuses = [],
  downloads = [],
  onClear,
  busy = false,
}: {
  count: number
  statuses?: BulkAction[]
  downloads?: BulkAction[]
  onClear: () => void
  busy?: boolean
}) {
  const menu = useAnchoredMenu(WIDTH)
  const label = `Bulk actions (${count})`

  const item = (action: BulkAction, icon?: boolean) => (
    <button
      key={action.key}
      type="button"
      role="menuitem"
      disabled={busy}
      onClick={() => {
        menu.close(true)
        action.onSelect()
      }}
      className={ITEM}
    >
      {icon && <Download className="size-4 text-muted-foreground" aria-hidden="true" />}
      {action.label}
    </button>
  )

  return (
    <>
      <button
        ref={menu.button}
        type="button"
        aria-haspopup="menu"
        aria-expanded={menu.open}
        onClick={menu.toggle}
        className={cn(
          'inline-flex h-10 shrink-0 items-center gap-2 rounded-full border border-primary/40 bg-primary/10 px-4 text-[13px] font-semibold text-primary shadow-xs transition duration-150 hover:bg-primary/15 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/40',
          menu.open && 'ring-4 ring-primary/10',
        )}
      >
        <ListChecks className="size-4" aria-hidden="true" />
        {busy ? 'Working…' : label}
        <ChevronDown className="size-4" aria-hidden="true" />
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
            {statuses.length > 0 && (
              <div role="group" aria-label="Change status">
                <p className="px-3 pb-1 pt-1.5 text-[12px] font-bold">Change status</p>
                {statuses.map((s) => item(s))}
              </div>
            )}
            {downloads.length > 0 && (
              <div
                role="group"
                aria-label="Download report"
                className={cn(statuses.length > 0 && 'mt-1 border-t border-border pt-1')}
              >
                {downloads.map((d) => item(d, true))}
              </div>
            )}
            <div className="mt-1 border-t border-border pt-1">
              <button
                type="button"
                role="menuitem"
                onClick={() => {
                  menu.close(true)
                  onClear()
                }}
                className={ITEM}
              >
                Clear selection
              </button>
            </div>
            {count >= MAX_SELECTED && (
              <p className="px-3 pb-1.5 pt-1 text-[11px] text-muted-foreground">
                At most {MAX_SELECTED} rows can be ticked at once.
              </p>
            )}
          </div>,
          document.body,
        )}
    </>
  )
}
