import { FileSpreadsheet, FileText } from 'lucide-react'
import { useState } from 'react'
import type { ListParams } from '../api'
import { apiMessage } from '../format'
import { RowButton } from '../ui'
import { downloadReport } from './download'
import type { ReportFormat } from './download'

/** CSV and PDF download buttons for a CPanel history table (same filters as the table, up to 10,000 rows). */
export function ExportMenu({ url, params }: { url: string; params: ListParams }) {
  const [busy, setBusy] = useState<ReportFormat | null>(null)
  const [error, setError] = useState<string | null>(null)

  async function run(format: ReportFormat) {
    setBusy(format)
    setError(null)
    try {
      await downloadReport(url, params, format)
    } catch (err) {
      setError(apiMessage(err))
    } finally {
      setBusy(null)
    }
  }

  return (
    <div className="flex items-center gap-1.5">
      <RowButton disabled={busy !== null} onClick={() => void run('csv')} aria-label="Export CSV">
        <FileSpreadsheet className="size-3.5" aria-hidden="true" />
        {busy === 'csv' ? 'Exporting…' : 'CSV'}
      </RowButton>
      <RowButton disabled={busy !== null} onClick={() => void run('pdf')} aria-label="Export PDF">
        <FileText className="size-3.5" aria-hidden="true" />
        {busy === 'pdf' ? 'Exporting…' : 'PDF'}
      </RowButton>
      {error && (
        <span role="alert" className="text-[12px] text-critical">
          {error}
        </span>
      )}
    </div>
  )
}
