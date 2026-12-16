import { useEffect, useMemo, useState } from 'react'
import { useSearchParams } from 'react-router'
import type { ListParams } from '../admin/api'
import type { TableState } from '../admin/use-table-state'

const PAGE_SIZES = [10, 25, 50, 100]
const RESERVED = new Set(['page', 'pageSize', 'search'])

/** Whole number from the URL, or the fallback when it is missing or not allowed. */
function readInt(value: string | null, fallback: number, allowed?: number[]): number {
  const n = Number(value)
  if (!Number.isInteger(n) || n < 1) return fallback
  return allowed && !allowed.includes(n) ? fallback : n
}

/**
 * Table state kept in the address bar (SRS FR-TBL-04): page, page size, search and every filter in `allowed` are
 * read from and written to the query string, so a filtered view can be bookmarked or shared and survives a
 * reload. Unknown parameters are ignored. The search box is debounced before it reaches the URL and the API.
 */
export function useUrlTableState(
  allowed: readonly string[],
): TableState & { setFilters: (changes: Record<string, string>) => void } {
  const [searchParams, setSearchParams] = useSearchParams()
  const urlSearch = searchParams.get('search') ?? ''
  const [search, setSearchValue] = useState(urlSearch)

  const page = readInt(searchParams.get('page'), 1)
  const pageSize = readInt(searchParams.get('pageSize'), 25, PAGE_SIZES)
  const allowedKey = allowed.join(',')
  const filters = useMemo(() => {
    const keys = allowedKey.split(',').filter((k) => k && !RESERVED.has(k))
    const out: Record<string, string> = {}
    for (const key of keys) {
      const value = searchParams.get(key)
      if (value) out[key] = value
    }
    return out
  }, [searchParams, allowedKey])

  // Push the typed search to the URL once the user stops typing.
  useEffect(() => {
    const id = window.setTimeout(() => {
      const value = search.trim()
      if (value === urlSearch) return
      setSearchParams(
        (current) => {
          const next = new URLSearchParams(current)
          if (value) next.set('search', value)
          else next.delete('search')
          next.delete('page')
          return next
        },
        { replace: true },
      )
    }, 300)
    return () => window.clearTimeout(id)
  }, [search, urlSearch, setSearchParams])

  function update(change: (next: URLSearchParams) => void, resetPage = true) {
    setSearchParams(
      (current) => {
        const next = new URLSearchParams(current)
        change(next)
        if (resetPage) next.delete('page')
        return next
      },
      { replace: true },
    )
  }

  const params = useMemo<ListParams>(
    () => ({ ...filters, page, pageSize, search: urlSearch || undefined }),
    [filters, page, pageSize, urlSearch],
  )

  return {
    page,
    pageSize,
    search,
    filters,
    setPage: (value) =>
      update((next) => (value > 1 ? next.set('page', String(value)) : next.delete('page')), false),
    setPageSize: (size) => update((next) => next.set('pageSize', String(size))),
    setSearch: setSearchValue,
    setFilter: (key, value) => update((next) => (value ? next.set(key, value) : next.delete(key))),
    /** Several filters in one URL change (e.g. a new module also clears its sub-module). */
    setFilters: (changes) =>
      update((next) => {
        for (const [key, value] of Object.entries(changes)) {
          if (value) next.set(key, value)
          else next.delete(key)
        }
      }),
    clearFilters: () =>
      update((next) => {
        for (const key of allowed) next.delete(key)
      }),
    params,
  }
}
