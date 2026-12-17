import { Search, X } from 'lucide-react'
import type { ActivityActor } from './api'
import { ActorMultiSelect } from './ActorMultiSelect'
import { CATEGORY_LABELS, RESOURCE_LABELS, labelOf } from './labels'

const FIELD =
  'h-10 rounded-lg border border-border bg-surface px-3 text-[13px] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring'

export interface ActivityFilterValues {
  search: string
  actor: string[]
  category: string
  resource: string
  from: string
  to: string
}

export const EMPTY_FILTERS: ActivityFilterValues = {
  search: '',
  actor: [],
  category: '',
  resource: '',
  from: '',
  to: '',
}

export const hasFilters = (v: ActivityFilterValues) =>
  v.search.trim() !== '' || v.actor.length > 0 || !!v.category || !!v.resource || !!v.from || !!v.to

/** Search, people, action type, resource type and the date range (India dates, both days included). */
export function ActivityFilters({
  values,
  onChange,
  actors,
  categories,
  resources,
}: {
  values: ActivityFilterValues
  onChange: (values: ActivityFilterValues) => void
  actors: ActivityActor[]
  categories: string[]
  resources: string[]
}) {
  const set = <K extends keyof ActivityFilterValues>(key: K, value: ActivityFilterValues[K]) =>
    onChange({ ...values, [key]: value })

  return (
    <div className="space-y-2" aria-label="Activity filters" role="search">
      <div className="grid gap-2 md:grid-cols-[minmax(14rem,2fr)_1fr_1fr_1fr]">
        <label className="relative block">
          <span className="sr-only">Search activity</span>
          <Search
            className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground"
            aria-hidden="true"
          />
          <input
            type="search"
            value={values.search}
            maxLength={100}
            onChange={(e) => set('search', e.target.value)}
            placeholder="Search actor, action, page, details…"
            className={`${FIELD} w-full pl-9`}
          />
        </label>
        <ActorMultiSelect
          actors={actors}
          selected={values.actor}
          onChange={(ids) => set('actor', ids)}
        />
        <select
          aria-label="Action type"
          value={values.category}
          onChange={(e) => set('category', e.target.value)}
          className={FIELD}
        >
          <option value="">All actions</option>
          {categories.map((c) => (
            <option key={c} value={c}>
              {labelOf(CATEGORY_LABELS, c)}
            </option>
          ))}
        </select>
        <select
          aria-label="Resource type"
          value={values.resource}
          onChange={(e) => set('resource', e.target.value)}
          className={FIELD}
        >
          <option value="">All resource types</option>
          {resources.map((r) => (
            <option key={r} value={r}>
              {labelOf(RESOURCE_LABELS, r)}
            </option>
          ))}
        </select>
      </div>
      <div className="flex flex-wrap items-center gap-2">
        <input
          type="date"
          aria-label="From date"
          value={values.from}
          max={values.to || undefined}
          onChange={(e) => set('from', e.target.value)}
          className={FIELD}
        />
        <span className="text-[12.5px] text-muted-foreground">to</span>
        <input
          type="date"
          aria-label="To date"
          value={values.to}
          min={values.from || undefined}
          onChange={(e) => set('to', e.target.value)}
          className={FIELD}
        />
        {hasFilters(values) && (
          <button
            type="button"
            onClick={() => onChange(EMPTY_FILTERS)}
            className="inline-flex h-10 items-center gap-1.5 rounded-lg border border-border px-3 text-[12.5px] font-medium hover:bg-accent focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
          >
            <X className="size-3.5" aria-hidden="true" />
            Clear filters
          </button>
        )}
      </div>
    </div>
  )
}
