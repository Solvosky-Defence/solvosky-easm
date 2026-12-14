import { RemoveWithDataDialog } from './RemoveWithDataDialog'
import type { RemoveMode } from './RemoveWithDataDialog'

/**
 * "Remove identifier": only the identifier (it is no longer scanned; what was found stays in the tool), or the
 * identifier with all its data (assets, findings and their history are deleted for good).
 */
export function RemoveIdentifierDialog({
  value,
  onRemove,
  onClose,
}: {
  value: string
  onRemove: (mode: RemoveMode) => void
  onClose: () => void
}) {
  return (
    <RemoveWithDataDialog
      title="Remove identifier"
      value={value}
      keepData={{
        title: 'Remove only the identifier',
        text: 'It is no longer scanned. Everything already found for it stays in the tool and its history is kept.',
      }}
      withData={{
        title: 'Remove the identifier and all its data',
        text: 'Deletes every asset, finding, comment and change history found for it, in every module. This cannot be undone.',
      }}
      keepLabel="Remove identifier"
      deleteLabel="Delete identifier and data"
      onRemove={onRemove}
      onClose={onClose}
    />
  )
}
