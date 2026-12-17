import { useMutation, useQueryClient } from '@tanstack/react-query'
import { apiClient } from '../../lib/api/client'
import { findingKeys, toApiStatus } from './findings-api'
import type { FindingStatus } from './types'

export type SelectionFormat = 'csv' | 'pdf'

const ACCEPT: Record<SelectionFormat, string> = { csv: 'text/csv', pdf: 'application/pdf' }

export interface BulkStatusResult {
  changed: number
  unchanged: number
}

/** One status for every ticked finding (all or nothing). Refreshes every findings list, summary and history. */
export function useBulkFindingStatus() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async ({ ids, status }: { ids: string[]; status: FindingStatus }) =>
      (
        await apiClient.post<BulkStatusResult>('/findings/bulk-status', {
          ids,
          status: toApiStatus(status),
        })
      ).data,
    onSuccess: () => queryClient.invalidateQueries({ queryKey: findingKeys.all }),
  })
}

/** Export endpoint of one module table (CSV of the ticked rows). */
export const moduleExportUrl = (module: string, sub: string) =>
  `/modules/${encodeURIComponent(module)}/${encodeURIComponent(sub)}/export`

/**
 * Downloads a report of just the ticked rows (POST: the IDs go in the body, not the address). The file name comes
 * from the API; the browser saves the file, nothing from it is shown on the page.
 */
export async function downloadSelectedFindings(
  url: string,
  ids: string[],
  format: SelectionFormat = 'csv',
) {
  const response = await apiClient.post<Blob>(
    url,
    format === 'csv' ? { ids } : { ids, format: 'Pdf' },
    { responseType: 'blob', headers: { Accept: ACCEPT[format] }, timeout: 120_000 },
  )
  const disposition = String(response.headers['content-disposition'] ?? '')
  const name = /filename="?([^";]+)"?/i.exec(disposition)?.[1] ?? `selected-findings.${format}`
  const href = URL.createObjectURL(response.data)
  const link = document.createElement('a')
  link.href = href
  link.download = name
  document.body.append(link)
  link.click()
  link.remove()
  URL.revokeObjectURL(href)
}
