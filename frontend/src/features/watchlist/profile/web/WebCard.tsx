import { Globe, ListChecks, Lock, Monitor, ShieldAlert, ShieldCheck } from 'lucide-react'
import type { LucideIcon } from 'lucide-react'
import type { ReactNode } from 'react'
import { useReveal } from '../../../dashboard/use-reveal'
import { TONE_COLOR } from './web-cards'
import type { CardIcon, WebCard as Card } from './web-cards'

const ICONS: Record<CardIcon, LucideIcon> = {
  lock: Lock,
  shield: ShieldCheck,
  list: ListChecks,
  globe: Globe,
  monitor: Monitor,
  admin: ShieldAlert,
}

/**
 * One Web Security card: icon and title, the status in its colour with a live dot, an optional bar that fills on
 * appear, and the facts underneath. Cards rise in one after another (no movement for reduced motion).
 */
export function WebCard({
  card,
  index,
  footer,
}: {
  card: Card
  index: number
  footer?: ReactNode
}) {
  const shown = useReveal()
  const Icon = ICONS[card.icon]
  const color = TONE_COLOR[card.tone]

  return (
    <section
      aria-label={card.title}
      className="web-card-in panel flex flex-col p-5 transition-transform duration-200 hover:-translate-y-0.5 motion-reduce:hover:translate-y-0"
      style={{ animationDelay: `${index * 90}ms` }}
    >
      <h3 className="flex items-center gap-2 text-[14.5px] font-semibold">
        <Icon className="size-4" style={{ color }} aria-hidden="true" />
        {card.title}
      </h3>
      <p
        className="mt-2 flex items-center gap-2 font-display text-[22px] font-bold"
        style={{ color }}
      >
        {card.tone !== 'muted' && (
          <span
            className="size-2 animate-pulse rounded-full motion-reduce:animate-none"
            style={{ background: color }}
            aria-hidden="true"
          />
        )}
        {card.status}
      </p>
      {card.meter !== undefined && (
        <div
          className="mt-3 h-1.5 overflow-hidden rounded-full bg-surface-2"
          role="meter"
          aria-label={`${card.title} level`}
          aria-valuemin={0}
          aria-valuemax={100}
          aria-valuenow={Math.round(card.meter)}
        >
          <div
            className="h-full rounded-full transition-[width] duration-1000 ease-out motion-reduce:transition-none"
            style={{ width: shown ? `${card.meter}%` : '0%', background: color }}
          />
        </div>
      )}
      <dl className="mt-4 space-y-2 border-t border-border pt-3 text-[13px]">
        {card.facts.map((fact) => (
          <div key={fact.label} className="flex items-start justify-between gap-4">
            <dt className="text-muted-foreground">{fact.label}</dt>
            <dd
              className="text-right font-medium"
              style={fact.tone ? { color: TONE_COLOR[fact.tone] } : undefined}
            >
              {fact.value}
            </dd>
          </div>
        ))}
      </dl>
      {footer && <div className="mt-3 text-[12.5px]">{footer}</div>}
    </section>
  )
}
