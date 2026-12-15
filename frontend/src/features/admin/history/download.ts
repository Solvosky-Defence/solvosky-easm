import { apiClient } from '../../../lib/api/client'
import type { ListParams } from '../api'

export type ReportFormat = 'csv' | 'pdf'

const ACCEPT: Record<ReportFormat, string> = { csv: 'text/csv', pdf: 'application/pdf' }

/** Downloads a CPanel history export (CSV or PDF) with the given filters; the file name comes from the API. */
export async function downloadReport(url: string, params: ListParams, format: ReportFormat) {
  const query = Object.fromEntries(
    Object.entries({ ...params, page: undefined, pageSize: undefined, format }).filter(
      ([, v]) => v !== undefined && v !== '',
    ),
  )
  const response = await apiClient.get<Blob>(url, {
    params: query,
    responseType: 'blob',
    headers: { Accept: ACCEPT[format] },
    timeout: 120_000,
  })
  const disposition = String(response.headers['content-disposition'] ?? '')
  const name = /filename="?([^";]+)"?/i.exec(disposition)?.[1] ?? `export.${format}`
  const link = document.createElement('a')
  const href = URL.createObjectURL(response.data)
  link.href = href
  link.download = name
  document.body.append(link)
  link.click()
  link.remove()
  URL.revokeObjectURL(href)
}
