import { Check, Minus } from 'lucide-react'
import { cn } from '../../../lib/cn'

/**
 * Round tick box of a table row (or the header: `mixed` when some rows on the page are ticked). A real button with
 * role="checkbox", so it works with the keyboard and screen readers; clicks do not open or expand the row.
 */
export function SelectCheckbox({
  checked,
  mixed = false,
  disabled = false,
  label,
  onChange,
}: {
  checked: boolean
  mixed?: boolean
  disabled?: boolean
  label: string
  onChange: () => void
}) {
  const on = checked || mixed
  return (
    <button
      type="button"
      role="checkbox"
      aria-checked={mixed ? 'mixed' : checked}
      aria-label={label}
      title={label}
      disabled={disabled}
      onClick={(e) => {
        e.stopPropagation()
        onChange()
      }}
      className={cn(
        'grid size-[18px] shrink-0 place-items-center rounded-full border-2 transition-colors duration-150 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/40 focus-visible:ring-offset-1 disabled:cursor-not-allowed disabled:opacity-40',
        on
          ? 'border-primary bg-primary text-primary-foreground'
          : 'border-muted-foreground/50 bg-surface hover:border-primary',
      )}
    >
      {mixed ? (
        <Minus className="size-3" strokeWidth={3} aria-hidden="true" />
      ) : checked ? (
        <Check className="size-3" strokeWidth={3} aria-hidden="true" />
      ) : null}
    </button>
  )
}
