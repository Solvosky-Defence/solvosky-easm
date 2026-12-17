import { Check, ChevronDown } from 'lucide-react'
import { useEffect, useRef, useState } from 'react'
import { cn } from '../../../lib/cn'
import type { ActivityActor } from './api'

/** "Everyone", one name, or "3 people" for the closed button. */
export function actorSummary(actors: ActivityActor[], selected: string[]): string {
  if (selected.length === 0) return 'Everyone'
  if (selected.length === 1) return actors.find((a) => a.id === selected[0])?.name ?? '1 person'
  return `${selected.length} people`
}

/** Picks several people of the organisation, with "Select all" and "Clear" (empty = everyone). */
export function ActorMultiSelect({
  actors,
  selected,
  onChange,
}: {
  actors: ActivityActor[]
  selected: string[]
  onChange: (ids: string[]) => void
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

  const toggle = (id: string) =>
    onChange(selected.includes(id) ? selected.filter((s) => s !== id) : [...selected, id])

  return (
    <div ref={ref} className="relative">
      <button
        type="button"
        aria-haspopup="listbox"
        aria-expanded={open}
        aria-label={`People: ${actorSummary(actors, selected)}`}
        onClick={() => setOpen((o) => !o)}
        className="flex h-10 w-full min-w-44 items-center justify-between gap-2 rounded-lg border border-border bg-surface px-3 text-[13px] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
      >
        <span className="truncate">{actorSummary(actors, selected)}</span>
        <ChevronDown className="size-4 shrink-0 text-muted-foreground" aria-hidden="true" />
      </button>
      {open && (
        <div className="absolute z-30 mt-1 w-64 rounded-lg border border-border bg-surface p-1 shadow-xl">
          <div className="flex items-center justify-between border-b border-border px-2 py-1.5 text-[11.5px] font-semibold">
            <button
              type="button"
              className="hover:text-primary"
              onClick={() => onChange(actors.map((a) => a.id))}
            >
              Select all
            </button>
            <button
              type="button"
              className="text-muted-foreground hover:text-primary"
              onClick={() => onChange([])}
            >
              Clear
            </button>
          </div>
          <ul
            role="listbox"
            aria-multiselectable="true"
            aria-label="People"
            className="max-h-64 overflow-y-auto py-1"
          >
            {actors.length === 0 && (
              <li className="px-2 py-1.5 text-[12.5px] text-muted-foreground">No people yet</li>
            )}
            {actors.map((a) => {
              const checked = selected.includes(a.id)
              return (
                <li key={a.id} role="option" aria-selected={checked}>
                  <button
                    type="button"
                    onClick={() => toggle(a.id)}
                    className="flex w-full items-center gap-2 rounded-md px-2 py-1.5 text-left text-[13px] hover:bg-accent"
                  >
                    <span
                      className={cn(
                        'grid size-4 shrink-0 place-items-center rounded border',
                        checked
                          ? 'border-primary bg-primary text-primary-foreground'
                          : 'border-border',
                      )}
                      aria-hidden="true"
                    >
                      {checked && <Check className="size-3" />}
                    </span>
                    <span className="min-w-0 flex-1 truncate">{a.name}</span>
                    <span className="text-[11px] text-muted-foreground">{a.role}</span>
                  </button>
                </li>
              )
            })}
          </ul>
        </div>
      )}
    </div>
  )
}
