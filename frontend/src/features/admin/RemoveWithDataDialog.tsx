import { Archive, Trash2 } from 'lucide-react'
import { useState } from 'react'
import type { ReactNode } from 'react'
import { cn } from '../../lib/cn'
import { Modal } from './ui'

export type RemoveMode = 'keepData' | 'withData'

/** Texts of one choice in the dialog. */
export interface RemoveChoice {
  title: string
  text: string
}

/**
 * Removal with two choices (CPanel identifiers and organisations): remove only the record and keep what was found,
 * or remove it with all its data, deleted for good. The second one is permanent, so its name must be typed to
 * confirm it.
 */
export function RemoveWithDataDialog({
  title,
  value,
  keepData,
  withData,
  keepLabel,
  deleteLabel,
  onRemove,
  onClose,
}: {
  title: string
  /** Name of what is removed; typed to confirm the permanent choice. */
  value: string
  keepData: RemoveChoice
  withData: RemoveChoice
  keepLabel: string
  deleteLabel: string
  onRemove: (mode: RemoveMode) => void
  onClose: () => void
}) {
  const [mode, setMode] = useState<RemoveMode>('keepData')
  const [typed, setTyped] = useState('')
  const [error, setError] = useState<string | null>(null)
  const everything = mode === 'withData'

  return (
    <Modal
      title={title}
      description={value}
      error={error}
      submitLabel={everything ? deleteLabel : keepLabel}
      onClose={onClose}
      onSubmit={() => {
        if (everything && typed.trim() !== value) {
          setError(`Type ${value} to confirm that its data is deleted for good.`)
          return
        }
        onRemove(mode)
        onClose()
      }}
    >
      <fieldset className="space-y-2.5">
        <legend className="mb-2 text-[13px] text-muted-foreground">
          What should happen to <b className="text-foreground">{value}</b>?
        </legend>
        <Choice
          checked={!everything}
          onChoose={() => {
            setMode('keepData')
            setError(null)
          }}
          icon={<Archive className="size-4" aria-hidden="true" />}
          title={keepData.title}
          text={keepData.text}
        />
        <Choice
          checked={everything}
          danger
          onChoose={() => {
            setMode('withData')
            setError(null)
          }}
          icon={<Trash2 className="size-4" aria-hidden="true" />}
          title={withData.title}
          text={withData.text}
        />
      </fieldset>

      {everything && (
        <label className="block space-y-1.5 text-[12.5px] font-medium">
          Type <b className="font-mono">{value}</b> to confirm
          <input
            value={typed}
            autoComplete="off"
            spellCheck={false}
            maxLength={300}
            onChange={(e) => {
              setTyped(e.target.value)
              setError(null)
            }}
            className="h-9 w-full rounded-lg border border-input bg-surface px-3 font-mono text-[13px] focus:border-critical focus:outline-none focus:ring-4 focus:ring-critical/10"
          />
        </label>
      )}
    </Modal>
  )
}

function Choice({
  checked,
  danger = false,
  onChoose,
  icon,
  title,
  text,
}: {
  checked: boolean
  danger?: boolean
  onChoose: () => void
  icon: ReactNode
  title: string
  text: string
}) {
  return (
    <label
      className={cn(
        'flex cursor-pointer gap-3 rounded-xl border p-3.5 transition-colors',
        checked
          ? danger
            ? 'border-critical/50 bg-critical/5'
            : 'border-primary/50 bg-primary/5'
          : 'border-border hover:bg-accent/60',
      )}
    >
      <input
        type="radio"
        name="remove-mode"
        checked={checked}
        onChange={onChoose}
        className={cn('mt-1', danger ? 'accent-critical' : 'accent-primary')}
      />
      <span
        className={cn(
          'grid size-8 shrink-0 place-items-center rounded-lg',
          danger ? 'bg-critical/10 text-critical' : 'bg-primary/10 text-primary',
        )}
      >
        {icon}
      </span>
      <span className="min-w-0">
        <span className={cn('block text-[13px] font-semibold', danger && 'text-critical')}>
          {title}
        </span>
        <span className="mt-0.5 block text-[12px] leading-snug text-muted-foreground">{text}</span>
      </span>
    </label>
  )
}
