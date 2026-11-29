import { useCallback, useMemo } from 'react'
import { useSearchParams } from 'react-router'
import { parseTableParams, writeTableParams } from '../lib/table-params'
import type { TableParams, TableParamsOptions } from '../lib/table-params'

/**
 * Reads and updates table state in the URL. Changing sort, search or page size resets to page 1.
 * Use the returned params in the TanStack Query key so each page/sort/search is cached separately.
 */
export function useTableParams(options: TableParamsOptions) {
  const [searchParams, setSearchParams] = useSearchParams()
  const { allowedSort, defaultSort, defaultPageSize } = options

  const params = useMemo(
    () => parseTableParams(searchParams, { allowedSort, defaultSort, defaultPageSize }),
    [searchParams, allowedSort, defaultSort, defaultPageSize],
  )

  const update = useCallback(
    (changes: Partial<TableParams>) => {
      setSearchParams(
        (current) => {
          const resetsPage = 'sort' in changes || 'search' in changes || 'pageSize' in changes
          const merged: TableParams = {
            ...parseTableParams(current, { allowedSort, defaultSort, defaultPageSize }),
            ...changes,
          }
          if (resetsPage && !('page' in changes)) {
            merged.page = 1
          }
          return writeTableParams(current, merged, { allowedSort, defaultSort, defaultPageSize })
        },
        { replace: true },
      )
    },
    [setSearchParams, allowedSort, defaultSort, defaultPageSize],
  )

  return [params, update] as const
}
