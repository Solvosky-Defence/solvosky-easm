import { cn } from '../../../lib/cn'
import type { TabSpec } from './asset-types'

/** Pill tabs of the asset page (the identifier type decides which tabs exist). */
export function ProfileTabs({
  tabs,
  active,
  onChange,
}: {
  tabs: readonly TabSpec[]
  active: string
  onChange: (key: string) => void
}) {
  return (
    <div
      role="tablist"
      aria-label="Asset details"
      className="mb-4 flex gap-1.5 overflow-x-auto pb-1"
    >
      {tabs.map((t) => (
        <button
          key={t.key}
          type="button"
          role="tab"
          aria-selected={t.key === active}
          onClick={() => onChange(t.key)}
          className={cn(
            'shrink-0 rounded-full px-4 py-1.5 text-[13px] font-medium transition-colors',
            t.key === active
              ? 'bg-foreground text-background'
              : 'text-muted-foreground hover:bg-accent hover:text-foreground',
          )}
        >
          {t.label}
        </button>
      ))}
    </div>
  )
}
