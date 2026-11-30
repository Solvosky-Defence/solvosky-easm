import { History, MessageSquare, ShieldAlert, ShieldOff } from 'lucide-react'
import { useState } from 'react'
import { cn } from '../../lib/cn'
import { Modal, fieldClass } from '../admin/ui'
import type { ResultRow, RowActivity } from './types'

export const COMMENT_MAX_LENGTH = 2000

const activityIcon = { comment: MessageSquare, status: History, takedown: ShieldOff } as const

/**
 * Comments & History for one result (Threat360 "Comments & History"). In the design preview comments are
 * kept in the page only; in Phase F they are saved through the findings API and written to the audit log.
 */
export function CommentsDialog({
  row,
  subject,
  activity,
  readOnly,
  onAdd,
  onClose,
}: {
  row: ResultRow
  subject: string
  activity: RowActivity[]
  readOnly: boolean
  onAdd: (text: string) => void
  onClose: () => void
}) {
  const [text, setText] = useState('')
  const [error, setError] = useState<string | null>(null)

  const submit = () => {
    const value = text.trim()
    if (value.length < 2) return setError('Write a comment first.')
    if (value.length > COMMENT_MAX_LENGTH)
      return setError(`Keep comments under ${COMMENT_MAX_LENGTH} characters.`)
    onAdd(value)
    setText('')
    setError(null)
  }

  return (
    <Modal
      title="Comments & History"
      description={`${row.id} · ${subject}`}
      onClose={onClose}
      onSubmit={readOnly ? undefined : submit}
      submitLabel="Submit Comment"
      error={error}
    >
      <label className="block space-y-1.5 text-[13px] font-medium">
        Add Comment
        <textarea
          value={text}
          onChange={(e) => setText(e.target.value)}
          maxLength={COMMENT_MAX_LENGTH}
          rows={3}
          disabled={readOnly}
          placeholder={
            readOnly
              ? 'Comments can be added once results arrive from scans.'
              : 'What did you check or decide?'
          }
          className={cn(fieldClass, 'h-auto py-2')}
        />
      </label>

      <div>
        <p className="mb-2 text-[11px] font-semibold uppercase tracking-wider text-muted-foreground">
          History & Past Comments
        </p>
        {activity.length === 0 ? (
          <p className="rounded-lg border border-dashed border-border px-3 py-4 text-center text-xs text-muted-foreground">
            No comments or changes yet.
          </p>
        ) : (
          <ol className="space-y-2">
            {[...activity].reverse().map((item, i) => {
              const Icon = activityIcon[item.kind]
              return (
                <li
                  key={`${item.at}-${i}`}
                  className="flex gap-2.5 rounded-lg border border-border bg-surface-2 px-3 py-2"
                >
                  <Icon
                    className="mt-0.5 size-3.5 shrink-0 text-muted-foreground"
                    aria-hidden="true"
                  />
                  <div className="min-w-0">
                    <p className="whitespace-pre-wrap break-words text-[12.5px]">{item.text}</p>
                    <p className="mt-0.5 font-mono text-[10.5px] text-muted-foreground">
                      {item.at}
                    </p>
                  </div>
                </li>
              )
            })}
          </ol>
        )}
      </div>
    </Modal>
  )
}

/** Confirms a takedown request for an impersonating asset. Filing for real arrives with Phase H. */
export function TakedownDialog({
  row,
  subject,
  onConfirm,
  onClose,
}: {
  row: ResultRow
  subject: string
  onConfirm: (note: string) => void
  onClose: () => void
}) {
  const [note, setNote] = useState('')
  return (
    <Modal
      title="Request takedown"
      description={`${row.id} · ${subject}`}
      onClose={onClose}
      onSubmit={() => onConfirm(note.trim())}
      submitLabel="Send takedown request"
    >
      <p className="flex gap-2 rounded-lg border border-amber/30 bg-amber/10 px-3 py-2 text-xs text-amber">
        <ShieldAlert className="size-4 shrink-0" aria-hidden="true" />A takedown asks the host,
        registrar or platform to remove this asset. It needs an approved Power of Attorney for your
        organisation.
      </p>
      <label className="block space-y-1.5 text-[13px] font-medium">
        Note for the analyst (optional)
        <textarea
          value={note}
          onChange={(e) => setNote(e.target.value)}
          maxLength={COMMENT_MAX_LENGTH}
          rows={3}
          className={cn(fieldClass, 'h-auto py-2')}
        />
      </label>
    </Modal>
  )
}

/** Full text of a long cell (impact, description). Rendered as text only. */
export function TextDialog({
  title,
  text,
  onClose,
}: {
  title: string
  text: string
  onClose: () => void
}) {
  return (
    <Modal title={title} onClose={onClose}>
      <p className="whitespace-pre-wrap break-words text-[13px] leading-relaxed">{text}</p>
    </Modal>
  )
}

/**
 * Sensitive values (leaked secrets, card data) are never sent to the browser masked-then-unmasked.
 * Revealing will call the API, needs its own permission and is audit-logged per reveal (SEC-AZ-09).
 */
export function RevealDialog({
  row,
  field,
  onClose,
}: {
  row: ResultRow
  field: string
  onClose: () => void
}) {
  return (
    <Modal title="Reveal sensitive value" description={`${row.id} · ${field}`} onClose={onClose}>
      <p className="text-[13px] leading-relaxed">
        This value is masked to protect the people it belongs to. Revealing it requires the{' '}
        <b>Reveal sensitive data</b> permission and every reveal is recorded in your organisation's
        audit log.
      </p>
      <p className="rounded-lg border border-border bg-surface-2 px-3 py-2 text-xs text-muted-foreground">
        Revealing becomes available when the Dark Web module is connected to live data.
      </p>
    </Modal>
  )
}
