import {
  CircleCheck,
  History,
  Inbox,
  LoaderCircle,
  MessageSquare,
  Send,
  ShieldAlert,
  ShieldOff,
  X,
} from 'lucide-react'
import { useEffect, useId, useLayoutEffect, useRef, useState, type CSSProperties } from 'react'
import { cn } from '../../lib/cn'
import { Modal, fieldClass } from '../admin/ui'
import type { ResultRow, RowActivity } from './types'

export const COMMENT_MAX_LENGTH = 2000

/** How long the close animation runs before the dialog is removed (matches .dialog-pop in index.css). */
const CLOSE_MS = 150

const activityStyle = {
  comment: {
    icon: MessageSquare,
    label: 'Comment',
    tone: 'bg-primary/12 text-primary ring-primary/25',
  },
  status: { icon: History, label: 'Status change', tone: 'bg-amber/12 text-amber ring-amber/25' },
  takedown: {
    icon: ShieldOff,
    label: 'Takedown',
    tone: 'bg-critical/12 text-critical ring-critical/25',
  },
} as const

type CommentsTab = 'add' | 'history'

/**
 * Comments & History for one result – the same dialog in every module. Two tabs: "Add Comment" (Ctrl+Enter sends)
 * and "History & Past Comments" (newest first, as plain text). Comments are saved through the findings API and
 * written to the audit log; while saving the button shows a spinner, on success the History tab opens, on failure
 * the error is shown and the text is kept. Opens and closes with a short animation (none with reduced motion).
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
  /** Saves the comment; a rejected promise shows its message and keeps the text. */
  onAdd: (text: string) => Promise<unknown> | void
  onClose: () => void
}) {
  const ref = useRef<HTMLDialogElement>(null)
  const textRef = useRef<HTMLTextAreaElement>(null)
  const titleId = useId()
  const textId = useId()
  const [tab, setTab] = useState<CommentsTab>(readOnly ? 'history' : 'add')
  const [text, setText] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [sending, setSending] = useState(false)
  const [saved, setSaved] = useState(false)
  const [closing, setClosing] = useState(false)

  useEffect(() => {
    const dialog = ref.current
    if (dialog && !dialog.open) dialog.showModal()
    return () => dialog?.close()
  }, [])

  // Focus the text box when the Add tab opens.
  useEffect(() => {
    if (tab === 'add' && !readOnly) textRef.current?.focus()
  }, [tab, readOnly])

  // Hide the "Comment added" note after a moment.
  useEffect(() => {
    if (!saved) return
    const timer = window.setTimeout(() => setSaved(false), 2500)
    return () => window.clearTimeout(timer)
  }, [saved])

  const close = () => {
    if (closing) return
    setClosing(true)
    window.setTimeout(onClose, CLOSE_MS)
  }

  const submit = async () => {
    if (sending || readOnly) return
    const value = text.trim()
    if (value.length < 2) return setError('Write a comment first.')
    if (value.length > COMMENT_MAX_LENGTH)
      return setError(`Keep comments under ${COMMENT_MAX_LENGTH} characters.`)
    setError(null)
    setSending(true)
    try {
      await onAdd(value)
      setText('')
      setSaved(true)
      setTab('history')
    } catch (e) {
      setError(
        e instanceof Error && e.message ? e.message : 'The comment could not be saved. Try again.',
      )
    } finally {
      setSending(false)
    }
  }

  const history = [...activity].reverse()
  const remaining = COMMENT_MAX_LENGTH - text.length

  return (
    <dialog
      ref={ref}
      aria-labelledby={titleId}
      data-closing={closing ? '' : undefined}
      onCancel={(event) => {
        event.preventDefault()
        close()
      }}
      onClick={(event) => {
        // A click on the dimmed area around the box closes it.
        if (event.target === event.currentTarget) close()
      }}
      className="dialog-pop m-auto w-[calc(100%-2rem)] max-w-xl rounded-2xl border border-border bg-card p-0 text-card-foreground shadow-2xl ring-1 ring-black/5 backdrop:bg-black/55 backdrop:backdrop-blur-sm"
    >
      <div className="flex items-start justify-between gap-4 px-6 pb-2 pt-5">
        <div className="flex min-w-0 items-center gap-3">
          <span className="grid size-10 shrink-0 place-items-center rounded-xl bg-primary/12 text-primary ring-1 ring-primary/20">
            <MessageSquare className="size-[18px]" aria-hidden="true" />
          </span>
          <div className="min-w-0">
            <h2 id={titleId} className="font-display text-lg font-bold leading-tight">
              Comments & History
            </h2>
            <p
              className="mt-0.5 truncate text-xs text-muted-foreground"
              title={`${row.id} · ${subject}`}
            >
              {`${row.id} · ${subject}`}
            </p>
          </div>
        </div>
        <button
          type="button"
          aria-label="Close"
          onClick={close}
          className="grid size-8 shrink-0 place-items-center rounded-lg text-muted-foreground transition duration-200 hover:rotate-90 hover:bg-accent hover:text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/40 active:scale-90"
        >
          <X className="size-4" aria-hidden="true" />
        </button>
      </div>

      <Tabs tab={tab} onChange={setTab} historyCount={activity.length} addDisabled={readOnly} />

      <div className="max-h-[60vh] overflow-y-auto px-6 pb-6 pt-5">
        <div role="tabpanel" id={`${titleId}-add`} hidden={tab !== 'add'} className="panel-in">
          <form
            noValidate
            onSubmit={(event) => {
              event.preventDefault()
              void submit()
            }}
            className="space-y-3"
          >
            <label htmlFor={textId} className="sr-only">
              Add Comment
            </label>
            <div className="relative">
              <textarea
                ref={textRef}
                id={textId}
                value={text}
                onChange={(e) => {
                  setText(e.target.value)
                  if (error) setError(null)
                }}
                onKeyDown={(e) => {
                  if (e.key === 'Enter' && (e.ctrlKey || e.metaKey)) {
                    e.preventDefault()
                    void submit()
                  }
                }}
                maxLength={COMMENT_MAX_LENGTH}
                rows={5}
                disabled={readOnly || sending}
                aria-invalid={error ? true : undefined}
                placeholder={
                  readOnly
                    ? 'Comments can be added once results arrive from scans.'
                    : 'Enter your comment here… What did you check or decide?'
                }
                className={cn(
                  fieldClass,
                  'h-auto min-h-32 resize-y rounded-xl py-3 leading-relaxed shadow-sm transition-[border-color,box-shadow] duration-200 hover:border-primary/50',
                  error && 'border-critical focus:border-critical focus:ring-critical/10',
                )}
              />
              <span
                className={cn(
                  'pointer-events-none absolute bottom-2.5 right-3 font-mono text-[10.5px] tabular-nums transition-opacity',
                  text.length === 0 ? 'opacity-0' : 'opacity-100',
                  remaining < 100 ? 'text-amber' : 'text-muted-foreground',
                )}
                aria-hidden="true"
              >
                {text.length}/{COMMENT_MAX_LENGTH}
              </span>
            </div>

            {error && (
              <p
                role="alert"
                className="panel-in rounded-lg border border-critical/30 bg-critical/10 px-3 py-2 text-xs text-critical"
              >
                {error}
              </p>
            )}

            {!readOnly && (
              <div className="flex flex-wrap items-center justify-between gap-3">
                <p className="text-[11px] text-muted-foreground">
                  <kbd className="rounded border border-border bg-surface-2 px-1 font-mono text-[10px]">
                    Ctrl
                  </kbd>{' '}
                  +{' '}
                  <kbd className="rounded border border-border bg-surface-2 px-1 font-mono text-[10px]">
                    Enter
                  </kbd>{' '}
                  to send · saved to the audit log
                </p>
                <button
                  type="submit"
                  disabled={sending}
                  aria-label="Submit Comment"
                  className="group inline-flex h-10 items-center gap-2 rounded-xl bg-primary px-5 text-[13px] font-semibold text-primary-foreground shadow-md shadow-primary/25 transition duration-200 hover:-translate-y-0.5 hover:bg-primary/90 hover:shadow-lg hover:shadow-primary/30 focus-visible:outline-none focus-visible:ring-4 focus-visible:ring-primary/30 active:translate-y-0 active:scale-[0.97] disabled:pointer-events-none disabled:opacity-70"
                >
                  {sending ? (
                    <LoaderCircle className="size-4 animate-spin" aria-hidden="true" />
                  ) : (
                    <Send
                      className="size-4 transition-transform duration-200 group-hover:translate-x-0.5"
                      aria-hidden="true"
                    />
                  )}
                  {sending ? 'Saving…' : 'Submit Comment'}
                </button>
              </div>
            )}
          </form>
        </div>

        <div
          role="tabpanel"
          id={`${titleId}-history`}
          hidden={tab !== 'history'}
          className="panel-in"
        >
          {saved && (
            <p
              role="status"
              className="panel-in mb-3 flex items-center gap-2 rounded-lg border border-emerald/30 bg-emerald/10 px-3 py-2 text-xs font-medium text-emerald"
            >
              <CircleCheck className="size-4" aria-hidden="true" />
              Comment added
            </p>
          )}
          {history.length === 0 ? (
            <div className="flex flex-col items-center rounded-xl border border-dashed border-border px-4 py-8 text-center">
              <span className="grid size-10 place-items-center rounded-full bg-surface-2 text-muted-foreground">
                <Inbox className="size-5" aria-hidden="true" />
              </span>
              <p className="mt-3 text-sm font-medium">No comments or changes yet</p>
              <p className="mt-1 text-xs text-muted-foreground">
                Comments and status changes for this result appear here.
              </p>
            </div>
          ) : (
            <ol className="relative space-y-3 before:absolute before:bottom-3 before:left-[15px] before:top-3 before:w-px before:bg-border">
              {history.map((item, i) => {
                const style = activityStyle[item.kind]
                const Icon = style.icon
                return (
                  <li
                    key={`${item.at}-${i}`}
                    className="timeline-item relative flex gap-3"
                    style={{ '--i': Math.min(i, 10) } as CSSProperties}
                  >
                    <span
                      className={cn(
                        'relative z-10 grid size-8 shrink-0 place-items-center rounded-full ring-1',
                        style.tone,
                      )}
                    >
                      <Icon className="size-3.5" aria-hidden="true" />
                    </span>
                    <div className="min-w-0 flex-1 rounded-xl border border-border bg-surface-2/60 px-3.5 py-2.5 transition duration-200 hover:border-primary/30 hover:bg-surface-2 hover:shadow-sm">
                      <div className="flex flex-wrap items-center justify-between gap-x-3 gap-y-0.5">
                        <span className="text-[11px] font-semibold uppercase tracking-wider text-muted-foreground">
                          {style.label}
                        </span>
                        <time className="font-mono text-[10.5px] text-muted-foreground">
                          {item.at}
                        </time>
                      </div>
                      <p className="mt-1 whitespace-pre-wrap break-words text-[13px] leading-relaxed">
                        {item.text}
                      </p>
                    </div>
                  </li>
                )
              })}
            </ol>
          )}
        </div>
      </div>
    </dialog>
  )
}

/** The two tabs with a sliding underline; arrow keys move between them. */
function Tabs({
  tab,
  onChange,
  historyCount,
  addDisabled,
}: {
  tab: CommentsTab
  onChange: (tab: CommentsTab) => void
  historyCount: number
  addDisabled: boolean
}) {
  const listRef = useRef<HTMLDivElement>(null)
  const [bar, setBar] = useState<{ left: number; width: number } | null>(null)

  useLayoutEffect(() => {
    const active = listRef.current?.querySelector<HTMLElement>('[aria-selected="true"]')
    if (active) setBar({ left: active.offsetLeft, width: active.offsetWidth })
  }, [tab, historyCount])

  const tabs: { id: CommentsTab; label: string; disabled: boolean }[] = [
    { id: 'add', label: 'Add Comment', disabled: addDisabled },
    { id: 'history', label: 'History & Past Comments', disabled: false },
  ]

  return (
    <div className="px-6">
      <div
        ref={listRef}
        role="tablist"
        aria-label="Comments"
        className="relative flex gap-6 border-b border-border"
        onKeyDown={(e) => {
          if (e.key !== 'ArrowRight' && e.key !== 'ArrowLeft') return
          e.preventDefault()
          const next = tab === 'add' ? 'history' : 'add'
          if (!(next === 'add' && addDisabled)) onChange(next)
        }}
      >
        {tabs.map((t) => (
          <button
            key={t.id}
            type="button"
            role="tab"
            aria-selected={tab === t.id}
            tabIndex={tab === t.id ? 0 : -1}
            disabled={t.disabled}
            onClick={() => onChange(t.id)}
            className={cn(
              'relative inline-flex items-center gap-2 py-3 text-[13.5px] font-medium transition-colors duration-200 focus-visible:outline-none focus-visible:text-primary disabled:cursor-not-allowed disabled:opacity-50',
              tab === t.id ? 'text-primary' : 'text-muted-foreground hover:text-foreground',
            )}
          >
            {t.label}
            {t.id === 'history' && historyCount > 0 && (
              <span
                className={cn(
                  'grid h-[18px] min-w-[18px] place-items-center rounded-full px-1.5 text-[10px] font-bold tabular-nums transition-colors',
                  tab === 'history'
                    ? 'bg-primary text-primary-foreground'
                    : 'bg-surface-2 text-muted-foreground',
                )}
              >
                {historyCount}
              </span>
            )}
          </button>
        ))}
        {bar && (
          <span
            aria-hidden="true"
            className="absolute -bottom-px h-0.5 rounded-full bg-primary transition-[left,width] duration-300 ease-out"
            style={{ left: bar.left, width: bar.width }}
          />
        )}
      </div>
    </div>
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
