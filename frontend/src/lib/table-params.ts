// Table state (page, size, sort, search) lives in the URL so views can be shared and survive refresh
// (SRS FR-TBL-04). Values from the URL are untrusted: they are clamped and allow-listed here, and the API
// validates them again (docs/foundation/14).

export const PAGE_SIZES = [10, 25, 50, 100] as const
export const DEFAULT_PAGE_SIZE = 25
export const MAX_PAGE = 100_000
export const MAX_SEARCH_LENGTH = 100

export interface TableParams {
  page: number
  pageSize: number
  /** e.g. "-lastSeen" (descending) or "name". */
  sort?: string
  search?: string
}

export interface TableParamsOptions {
  /** Columns the API allows sorting by (same allow-list as the endpoint). */
  allowedSort: readonly string[]
  defaultSort?: string
  defaultPageSize?: number
}

function parsePositiveInt(value: string | null): number | undefined {
  if (!value || !/^\d{1,6}$/.test(value)) {
    return undefined
  }

  const parsed = Number.parseInt(value, 10)
  return parsed > 0 ? parsed : undefined
}

function sanitizeSort(value: string | null, allowed: readonly string[]): string | undefined {
  if (!value) {
    return undefined
  }

  const field = value.startsWith('-') ? value.slice(1) : value
  return allowed.includes(field) ? value : undefined
}

export function parseTableParams(
  search: URLSearchParams,
  options: TableParamsOptions,
): TableParams {
  const defaultPageSize = options.defaultPageSize ?? DEFAULT_PAGE_SIZE
  const requestedSize = parsePositiveInt(search.get('pageSize'))
  const pageSize = PAGE_SIZES.find((size) => size === requestedSize) ?? defaultPageSize
  const page = Math.min(parsePositiveInt(search.get('page')) ?? 1, MAX_PAGE)
  const sort = sanitizeSort(search.get('sort'), options.allowedSort) ?? options.defaultSort
  const searchText = search.get('search')?.trim().slice(0, MAX_SEARCH_LENGTH)

  return {
    page,
    pageSize,
    sort,
    search: searchText ? searchText : undefined,
  }
}

/** Writes table params into URL search params, leaving out defaults to keep URLs short. */
export function writeTableParams(
  current: URLSearchParams,
  params: TableParams,
  options: TableParamsOptions,
): URLSearchParams {
  const next = new URLSearchParams(current)
  const set = (key: string, value: string | undefined, defaultValue?: string) => {
    if (value === undefined || value === '' || value === defaultValue) {
      next.delete(key)
    } else {
      next.set(key, value)
    }
  }

  set('page', String(params.page), '1')
  set('pageSize', String(params.pageSize), String(options.defaultPageSize ?? DEFAULT_PAGE_SIZE))
  set('sort', params.sort, options.defaultSort)
  set('search', params.search)

  return next
}

/** Next sort value when a column header is clicked: ascending → descending → ascending. */
export function nextSort(current: string | undefined, field: string): string {
  return current === field ? `-${field}` : field
}
