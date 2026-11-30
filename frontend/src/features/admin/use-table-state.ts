import { useEffect, useMemo, useState } from 'react'
import type { ListParams } from './api'

export interface TableState {
  page: number
  pageSize: number
  search: string
  filters: Record<string, string>
  setPage: (page: number) => void
  setPageSize: (size: number) => void
  setSearch: (search: string) => void
  setFilter: (key: string, value: string) => void
  clearFilters: () => void
  /** Query parameters for the API: paging, debounced search and active filters. */
  params: ListParams
}

/**
 * Paging, search and filter state for a server-side CPanel list (docs/foundation/14). The search box is debounced
 * so the API is called once the user stops typing; changing search or filters goes back to page 1.
 */
export function useTableState(fixed: ListParams = {}, initialPageSize = 25): TableState {
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(initialPageSize)
  const [search, setSearchValue] = useState('')
  const [debounced, setDebounced] = useState('')
  const [filters, setFilters] = useState<Record<string, string>>({})

  useEffect(() => {
    const id = window.setTimeout(() => setDebounced(search.trim()), 300)
    return () => window.clearTimeout(id)
  }, [search])

  const fixedKey = JSON.stringify(fixed)
  const params = useMemo<ListParams>(
    () => ({
      ...(JSON.parse(fixedKey) as ListParams),
      ...filters,
      page,
      pageSize,
      search: debounced || undefined,
    }),
    [fixedKey, filters, page, pageSize, debounced],
  )

  return {
    page,
    pageSize,
    search,
    filters,
    setPage,
    setPageSize: (size) => {
      setPageSize(size)
      setPage(1)
    },
    setSearch: (value) => {
      setSearchValue(value)
      setPage(1)
    },
    setFilter: (key, value) => {
      setFilters((current) => {
        const next = { ...current }
        if (value) next[key] = value
        else delete next[key]
        return next
      })
      setPage(1)
    },
    clearFilters: () => {
      setFilters({})
      setPage(1)
    },
    params,
  }
}
