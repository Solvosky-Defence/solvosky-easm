import { CountUp } from './CountUp'

/** A headline number with a short coloured underline, its label and a hint, like a security console's key figure. */
export function BigStat({
  value,
  label,
  hint,
  color,
}: {
  value: number
  label: string
  hint?: string
  color: string
}) {
  return (
    <div className="flex flex-col py-2.5 first:pt-0 last:pb-0">
      <dt className="order-last mt-1.5 text-[11.5px] font-semibold">{label}</dt>
      <dd className="font-display text-3xl font-bold leading-none tabular-nums" style={{ color }}>
        <CountUp value={value} />
        <span
          className="mt-2 block h-0.5 w-7 rounded-full"
          style={{ backgroundColor: color }}
          aria-hidden="true"
        />
      </dd>
      {hint && <p className="order-last text-[10.5px] text-muted-foreground">{hint}</p>}
    </div>
  )
}
