import { cn } from '../../../lib/cn'
import type { Fact, Tone } from './rules'

const TONES: Record<Tone, string> = {
  good: 'text-emerald',
  warn: 'text-amber',
  bad: 'text-critical',
  muted: 'text-muted-foreground',
}

/** A titled card of "label … value" rows (asset information, monitoring, web security). */
export function FactList({ title, facts }: { title: string; facts: Fact[] }) {
  return (
    <section className="panel p-4" aria-label={title}>
      <h3 className="mb-2 text-[14px] font-semibold">{title}</h3>
      <dl className="divide-y divide-border">
        {facts.map((f) => (
          <div key={f.label} className="flex items-center justify-between gap-4 py-2.5 text-[13px]">
            <dt className="text-muted-foreground">{f.label}</dt>
            <dd className={cn('text-right font-medium', f.tone && TONES[f.tone])}>{f.value}</dd>
          </div>
        ))}
      </dl>
    </section>
  )
}
