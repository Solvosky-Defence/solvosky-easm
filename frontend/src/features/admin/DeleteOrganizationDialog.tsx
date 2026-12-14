import { RemoveWithDataDialog } from './RemoveWithDataDialog'
import type { RemoveMode } from './RemoveWithDataDialog'

/**
 * "Delete organization": hidden with its users disabled, its scan results kept – or also every scan result of it
 * deleted for good. The audit log is always kept.
 */
export function DeleteOrganizationDialog({
  name,
  onDelete,
  onClose,
}: {
  name: string
  onDelete: (mode: RemoveMode) => void
  onClose: () => void
}) {
  return (
    <RemoveWithDataDialog
      title="Delete organization"
      value={name}
      keepData={{
        title: 'Delete only the organization',
        text: 'It is hidden from the platform and all its users are disabled. Its scan results, history and audit log are kept.',
      }}
      withData={{
        title: 'Delete the organization and all its data',
        text: 'Also deletes every asset, finding, comment and change history of it, in every module. The audit log is kept. This cannot be undone.',
      }}
      keepLabel="Delete organization"
      deleteLabel="Delete organization and data"
      onRemove={onDelete}
      onClose={onClose}
    />
  )
}
