import type { LucideIcon } from 'lucide-react'
import { cn } from '../../../lib/cn'

/** An on/off button of the SpiderMap toolbar (its state is announced as pressed or not). */
export function ToolbarToggle({
  label,
  icon: Icon,
  pressed,
  onChange,
}: {
  label: string
  icon: LucideIcon
  pressed: boolean
  onChange: (pressed: boolean) => void
}) {
  return (
    <button
      type="button"
      aria-pressed={pressed}
      onClick={() => onChange(!pressed)}
      className={cn(
        'inline-flex h-9 items-center gap-1.5 rounded-lg border px-3 text-[12.5px] font-medium transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring',
        pressed
          ? 'border-primary/40 bg-primary/10 text-foreground'
          : 'border-border bg-card text-muted-foreground hover:bg-accent hover:text-foreground',
      )}
    >
      <Icon className="size-3.5" aria-hidden="true" />
      {label}
    </button>
  )
}
