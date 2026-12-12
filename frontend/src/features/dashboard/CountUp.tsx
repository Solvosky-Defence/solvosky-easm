import { useCountUp } from './use-count-up'

/** A number that counts up to its value when it first appears or changes; screen readers get the final value only. */
export function CountUp({ value, className }: { value: number; className?: string }) {
  const shown = useCountUp(value)
  return (
    <span className={className}>
      <span aria-hidden="true">{shown.toLocaleString('en-IN')}</span>
      <span className="sr-only">{value.toLocaleString('en-IN')}</span>
    </span>
  )
}
