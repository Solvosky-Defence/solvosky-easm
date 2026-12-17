import { Search, X } from 'lucide-react'
import type { ReactNode } from 'react'
import type { ActivityActor } from './api'
import { ActorMultiSelect } from './ActorMultiSelect'
import { DateRangePicker } from './DateRangePicker'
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

/** One row: people, action type, resource type and Clear on the left; dates, search and the actions (Export) on the right. */
export function ActivityFilters({
  values,
  onChange,
  actors,
  categories,
  resources,
  actions,
}: {
  values: ActivityFilterValues
  onChange: (values: ActivityFilterValues) => void
  actors: ActivityActor[]
  categories: string[]
  resources: string[]
  /** Buttons at the end of the row, e.g. Export. */
  actions?: ReactNode
}) {
  const set = <K extends keyof ActivityFilterValues>(key: K, value: ActivityFilterValues[K]) =>
    onChange({ ...values, [key]: value })

  return (
    <div className="flex flex-wrap items-center gap-2" aria-label="Activity filters" role="search">
      <div className="min-w-44 flex-1 sm:max-w-56">
        <ActorMultiSelect
          actors={actors}
          selected={values.actor}
          onChange={(ids) => set('actor', ids)}
        />
      </div>
      <select
        aria-label="Action type"
        value={values.category}
        onChange={(e) => set('category', e.target.value)}
        className={`${FIELD} min-w-40`}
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
        className={`${FIELD} min-w-44`}
      >
        <option value="">All resource types</option>
        {resources.map((r) => (
          <option key={r} value={r}>
            {labelOf(RESOURCE_LABELS, r)}
          </option>
        ))}
      </select>
      {hasFilters(values) && (
        <button
          type="button"
          onClick={() => onChange(EMPTY_FILTERS)}
          className="inline-flex h-10 items-center gap-1.5 whitespace-nowrap rounded-lg border border-border px-3 text-[12.5px] font-medium hover:bg-accent focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
        >
          <X className="size-3.5" aria-hidden="true" />
          Clear filters
        </button>
      )}

      {/* Dates, search and Export sit together at the end of the row. */}
      <div className="ml-auto flex w-full flex-wrap items-center gap-2 sm:w-auto sm:flex-nowrap">
        <DateRangePicker
          value={{ from: values.from, to: values.to }}
          onChange={(range) => onChange({ ...values, from: range.from, to: range.to })}
        />
        <label className="relative block w-full sm:w-64">
          <span className="sr-only">Search activity</span>
          <Search
            className="pointer-events-none absolute left-3.5 top-1/2 size-4 -translate-y-1/2 text-muted-foreground"
            aria-hidden="true"
          />
          <input
            type="search"
            value={values.search}
            maxLength={100}
            onChange={(e) => set('search', e.target.value)}
            placeholder="Search actor, action, page…"
            className="h-10 w-full rounded-full border border-input bg-surface pl-10 pr-4 text-[13px] shadow-xs outline-none transition-[border-color,box-shadow] hover:border-primary/40 focus:border-primary focus:ring-4 focus:ring-primary/10"
          />
        </label>
        {actions}
      </div>
    </div>
  )
}
