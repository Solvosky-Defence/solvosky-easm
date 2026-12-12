import type { CSSProperties, ReactNode } from 'react'

/** A small hover card for a chart; place it with `style` (left/top/transform) inside a relative parent. */
export function ChartTip({ style, children }: { style: CSSProperties; children: ReactNode }) {
  return (
    <div
      role="status"
      className="pointer-events-none absolute z-20 w-48 rounded-lg border border-border bg-popover px-3 py-2 text-[11.5px] shadow-xl"
      style={style}
    >
      {children}
    </div>
  )
}

/** One label and value line inside a ChartTip, with an optional colour key. */
export function TipRow({
  label,
  value,
  color,
}: {
  label: string
  value: ReactNode
  color?: string
}) {
  return (
    <p className="flex justify-between gap-2">
      <span className="inline-flex items-center gap-1.5 text-muted-foreground">
        {color && (
          <span
            className="size-2 rounded-sm"
            style={{ backgroundColor: color }}
            aria-hidden="true"
          />
        )}
        {label}
      </span>
      <span className="font-semibold tabular-nums">{value}</span>
    </p>
  )
}
