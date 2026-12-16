import { MessageSquare, History } from 'lucide-react'
import { useState } from 'react'
import { Skeleton } from '../../../components/ui/Skeleton'
import { apiMessage } from '../../admin/format'
import { toActivity, useAddFindingComment, useFindingEvents } from '../../modules/findings-api'
import { COMMENT_MAX_LENGTH } from '../../modules/RowDialogs'

const ICON = 'mt-0.5 size-3.5 shrink-0 text-muted-foreground'

/**
 * Timeline of the finding, newest first: detection, re-detection, status changes, assignment and comments (from
 * its append-only history), with a comment box for users who may comment. All text is shown as plain text.
 */
export function FindingTimeline({
  findingId,
  canComment,
}: {
  findingId: string
  canComment: boolean
}) {
  const { data, isLoading, error } = useFindingEvents(findingId)
  const add = useAddFindingComment()
  const [text, setText] = useState('')
  const [sendError, setSendError] = useState<string | null>(null)
  const entries = toActivity(data ?? []).reverse()

  async function send() {
    const value = text.trim()
    if (!value) return
    setSendError(null)
    try {
      await add.mutateAsync({ id: findingId, text: value })
      setText('')
    } catch (err) {
      setSendError(apiMessage(err))
    }
  }

  return (
    <section className="border-t border-border px-5 py-4" aria-label="Timeline">
      <h3 className="mb-3 text-[10px] font-semibold uppercase tracking-wider text-muted-foreground">
        Timeline
      </h3>
      {canComment && (
        <div className="mb-4">
          <label htmlFor="queue-comment" className="sr-only">
            Add a comment
          </label>
          <textarea
            id="queue-comment"
            rows={3}
            maxLength={COMMENT_MAX_LENGTH}
            value={text}
            onChange={(e) => setText(e.target.value)}
            placeholder="Add a comment for your team…"
            className="w-full resize-y rounded-lg border border-border bg-surface px-3 py-2 text-[13px] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
          />
          <div className="mt-1.5 flex items-center justify-between gap-2">
            <span className="text-[11px] text-muted-foreground">
              {text.length}/{COMMENT_MAX_LENGTH}
            </span>
            <button
              type="button"
              disabled={!text.trim() || add.isPending}
              onClick={() => void send()}
              className="rounded-lg bg-primary px-3 py-1.5 text-[12px] font-semibold text-primary-foreground hover:bg-primary/90 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring disabled:opacity-50"
            >
              {add.isPending ? 'Adding…' : 'Add comment'}
            </button>
          </div>
          {sendError && (
            <p role="alert" className="mt-1 text-[12px] text-critical">
              {sendError}
            </p>
          )}
        </div>
      )}
      {isLoading ? (
        <div className="space-y-2">
          <Skeleton className="h-3 w-3/4" />
          <Skeleton className="h-3 w-1/2" />
        </div>
      ) : error ? (
        <p className="text-[12.5px] text-muted-foreground">The timeline could not be loaded.</p>
      ) : entries.length === 0 ? (
        <p className="text-[12.5px] text-muted-foreground">Nothing recorded yet.</p>
      ) : (
        <ol className="space-y-3">
          {entries.map((e, i) => (
            <li key={`${e.at}-${i}`} className="flex gap-3">
              {e.kind === 'comment' ? (
                <MessageSquare className={ICON} aria-hidden="true" />
              ) : (
                <History className={ICON} aria-hidden="true" />
              )}
              <div className="min-w-0">
                <p className="text-[13px] break-words whitespace-pre-wrap">{e.text}</p>
                <p className="text-[11px] text-muted-foreground">{e.at}</p>
              </div>
            </li>
          ))}
        </ol>
      )}
    </section>
  )
}
