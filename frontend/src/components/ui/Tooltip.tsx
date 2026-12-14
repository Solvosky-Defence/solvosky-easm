import { useId } from 'react'
import type { ReactElement, ReactNode } from 'react'
import { cloneElement } from 'react'
import { cn } from '../../lib/cn'

/**
 * A small dark label that appears above its control on hover or keyboard focus (fades and slides in, no delay on
 * focus). Replaces the browser's plain title box. The control gets aria-describedby, so screen readers read it too.
 * Also shows over a disabled control, to say why it is disabled.
 */
export function Tooltip({
  label,
  side = 'top',
  children,
}: {
  label: ReactNode
  side?: 'top' | 'bottom'
  children: ReactElement<{ 'aria-describedby'?: string }>
}) {
  const id = useId()
  return (
    <span className="group/tip relative inline-flex">
      {cloneElement(children, { 'aria-describedby': id })}
      <span
        id={id}
        role="tooltip"
        className={cn(
          'pointer-events-none absolute left-1/2 z-50 w-max max-w-[16rem] -translate-x-1/2 rounded-lg bg-foreground px-2.5 py-1.5 text-center text-[11.5px] font-medium leading-snug text-background opacity-0 shadow-lg ring-1 ring-black/5 transition duration-150 ease-out group-focus-within/tip:opacity-100 group-hover/tip:opacity-100 group-hover/tip:delay-150 motion-reduce:transition-none',
          side === 'top'
            ? 'bottom-full mb-2 translate-y-1 group-focus-within/tip:translate-y-0 group-hover/tip:translate-y-0'
            : 'top-full mt-2 -translate-y-1 group-focus-within/tip:translate-y-0 group-hover/tip:translate-y-0',
        )}
      >
        {label}
        <span
          aria-hidden="true"
          className={cn(
            'absolute left-1/2 size-2 -translate-x-1/2 rotate-45 bg-foreground',
            side === 'top' ? '-bottom-1' : '-top-1',
          )}
        />
      </span>
    </span>
  )
}
