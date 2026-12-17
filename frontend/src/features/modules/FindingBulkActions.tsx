import { useState } from 'react'
import { BulkActionsMenu } from '../../components/data-table/selection/BulkActionsMenu'
import type { RowSelection } from '../../components/data-table/selection/use-row-selection'
import { describeError } from '../../lib/api/errors'
import { ConfirmModal } from '../admin/ui'
import { downloadSelectedFindings, useBulkFindingStatus } from './bulk-api'
import type { SelectionFormat } from './bulk-api'
import { FINDING_STATUSES } from './types'
import type { FindingStatus } from './types'

const FORMAT_LABEL: Record<SelectionFormat, string> = {
  csv: 'Download report (CSV)',
  pdf: 'Download report (PDF)',
}

/**
 * Bulk actions on the ticked findings of a table: change their status (after a confirmation) and download a report
 * of only those rows. Shown only while rows are ticked; each part only with its permission (the API checks again).
 */
export function FindingBulkActions({
  selection,
  canChangeStatus,
  exportUrl,
  formats = ['csv'],
  onError,
}: {
  selection: RowSelection
  canChangeStatus: boolean
  /** Export endpoint for the selection; null without the export permission. */
  exportUrl: string | null
  formats?: SelectionFormat[]
  onError: (message: string | null) => void
}) {
  const bulk = useBulkFindingStatus()
  const [pending, setPending] = useState<FindingStatus | null>(null)
  const [downloading, setDownloading] = useState(false)
  const count = selection.count
  if (count === 0) return null

  const ids = [...selection.selected]

  async function download(format: SelectionFormat) {
    if (!exportUrl) return
    onError(null)
    setDownloading(true)
    try {
      await downloadSelectedFindings(exportUrl, ids, format)
    } catch (e) {
      onError(describeError(e))
    } finally {
      setDownloading(false)
    }
  }

  function apply(status: FindingStatus) {
    onError(null)
    bulk.mutate(
      { ids, status },
      { onSuccess: () => selection.clear(), onError: (e) => onError(describeError(e)) },
    )
  }

  return (
    <>
      <BulkActionsMenu
        count={count}
        busy={bulk.isPending || downloading}
        statuses={
          canChangeStatus
            ? FINDING_STATUSES.map((s) => ({
                key: s,
                label: s,
                onSelect: () => setPending(s),
              }))
            : []
        }
        downloads={
          exportUrl
            ? formats.map((f) => ({
                key: f,
                label: FORMAT_LABEL[f],
                onSelect: () => void download(f),
              }))
            : []
        }
        onClear={selection.clear}
      />
      {pending && (
        <ConfirmModal
          title={`Mark ${count} ${count === 1 ? 'finding' : 'findings'} as ${pending}?`}
          message={
            <>
              Every ticked finding gets the status <b className="text-foreground">{pending}</b>.
              Each change is saved in its history and in the Audit Log.
            </>
          }
          confirmLabel={`Mark as ${pending}`}
          onConfirm={() => apply(pending)}
          onClose={() => setPending(null)}
        />
      )}
    </>
  )
}
