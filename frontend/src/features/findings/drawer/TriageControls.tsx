import { useState } from 'react'
import { apiMessage } from '../../admin/format'
import { toUiStatus, useChangeFindingStatus } from '../../modules/findings-api'
import type { ApiFindingStatus } from '../../modules/findings-api'
import { useAssignFinding, useFindingAssignees } from '../api'
import type { QueueFinding } from '../api'
import { STATUS_LABEL } from '../queue-options'

const SELECT =
  'h-9 w-full rounded-lg border border-border bg-surface px-2.5 text-[13px] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring disabled:opacity-60'

/**
 * Status and assignee of the open finding. Each control is shown only with its permission; without it the
 * current value is shown as text.
 */
export function TriageControls({
  finding,
  canChangeStatus,
  canAssign,
}: {
  finding: QueueFinding
  canChangeStatus: boolean
  canAssign: boolean
}) {
  const status = useChangeFindingStatus()
  const assign = useAssignFinding()
  const { data: people, isLoading: peopleLoading } = useFindingAssignees()
  const [error, setError] = useState<string | null>(null)

  async function changeStatus(value: ApiFindingStatus) {
    setError(null)
    try {
      await status.mutateAsync({ id: finding.id, status: toUiStatus(value) })
    } catch (err) {
      setError(apiMessage(err))
    }
  }

  async function changeAssignee(value: string) {
    setError(null)
    try {
      await assign.mutateAsync({ id: finding.id, assigneeId: value || null })
    } catch (err) {
      setError(apiMessage(err))
    }
  }

  // The current assignee stays selectable even if they are no longer an active member.
  const options = [...(people ?? [])]
  if (finding.assigneeId && !options.some((p) => p.id === finding.assigneeId)) {
    options.unshift({
      id: finding.assigneeId,
      name: finding.assigneeName ?? 'Former member',
      role: '',
    })
  }

  return (
    <section className="grid gap-3 border-b border-border px-5 py-4 sm:grid-cols-2">
      <label className="block text-[12px] font-medium text-muted-foreground">
        Status
        {canChangeStatus ? (
          <select
            aria-label="Status"
            className={`${SELECT} mt-1`}
            value={finding.status}
            disabled={status.isPending}
            onChange={(e) => void changeStatus(e.target.value as ApiFindingStatus)}
          >
            {(Object.keys(STATUS_LABEL) as ApiFindingStatus[]).map((s) => (
              <option key={s} value={s}>
                {STATUS_LABEL[s]}
              </option>
            ))}
          </select>
        ) : (
          <span className="mt-1 block text-[13px] text-foreground">
            {STATUS_LABEL[finding.status]}
          </span>
        )}
      </label>
      <label className="block text-[12px] font-medium text-muted-foreground">
        Assignee
        {canAssign ? (
          <select
            aria-label="Assignee"
            className={`${SELECT} mt-1`}
            value={finding.assigneeId ?? ''}
            disabled={assign.isPending || peopleLoading}
            onChange={(e) => void changeAssignee(e.target.value)}
          >
            <option value="">Unassigned</option>
            {options.map((p) => (
              <option key={p.id} value={p.id}>
                {p.role ? `${p.name} · ${p.role}` : p.name}
              </option>
            ))}
          </select>
        ) : (
          <span className="mt-1 block text-[13px] text-foreground">
            {finding.assigneeName ?? 'Unassigned'}
          </span>
        )}
      </label>
      {error && (
        <p role="alert" className="text-[12px] text-critical sm:col-span-2">
          {error}
        </p>
      )}
    </section>
  )
}
