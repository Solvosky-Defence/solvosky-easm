import { Globe, ShieldAlert, ShieldCheck } from 'lucide-react'
import { Link } from 'react-router'
import { runwayWidth } from './insight-charts'
import type { ExpiringItem } from './insights-api'
import { pageLink } from './insights-api'
import { RingGauge } from './RingGauge'
import { useReveal } from './use-reveal'

const SCALE = 60 // days a full bar stands for
const LIMIT = 5
const URGENT = 'var(--sev-critical)'
const SOON = 'var(--sev-medium)'
const LATER = 'var(--chart-4)'

const colorOf = (daysLeft: number) => (daysLeft <= 7 ? URGENT : daysLeft <= 30 ? SOON : LATER)

function date(day: string): string {
  return new Date(`${day}T00:00:00Z`).toLocaleDateString('en-IN', {
    day: 'numeric',
    month: 'short',
    year: 'numeric',
    timeZone: 'UTC',
  })
}

const left = (item: ExpiringItem) =>
  item.daysLeft < 0 ? `expired ${-item.daysLeft} days ago` : `${item.daysLeft} days left`

/**
 * Certificates and domains to renew: a status ring (within 7 days, within 30 days, later) and a bar per item showing
 * the time left on a 60-day scale. Each row opens its page.
 */
export function ExpiringSoon({ items }: { items: ExpiringItem[] }) {
  const shown = useReveal()

  if (items.length === 0) {
    return (
      <div className="flex flex-col items-center justify-center gap-2 py-8 text-center">
        <ShieldCheck className="size-8 text-emerald" aria-hidden="true" />
        <p className="text-sm font-semibold">Nothing to renew</p>
        <p className="text-xs text-muted-foreground">
          No certificate expires in 30 days and no domain in 60 days.
        </p>
      </div>
    )
  }

  const urgent = items.filter((i) => i.daysLeft <= 7).length
  const soon = items.filter((i) => i.daysLeft > 7 && i.daysLeft <= 30).length

  return (
    <div className="grid items-center gap-6 sm:grid-cols-[11rem_minmax(0,1fr)]">
      <RingGauge
        value={items.length}
        caption="to renew"
        badge={urgent > 0 ? { text: `${urgent} urgent`, color: URGENT } : undefined}
        parts={[
          { label: '7 days', value: urgent, color: URGENT },
          { label: '30 days', value: soon, color: SOON },
          { label: 'Later', value: items.length - urgent - soon, color: LATER },
        ]}
      />
      <ul className="space-y-1">
        {items.slice(0, LIMIT).map((item) => {
          const color = colorOf(item.daysLeft)
          const Icon = item.kind === 'Domain' ? Globe : ShieldAlert
          return (
            <li key={`${item.kind}-${item.name}`}>
              <Link
                to={pageLink(item.moduleCode, item.subModuleCode)}
                className="group block rounded-lg px-2 py-2 transition-colors hover:bg-accent/60 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/40"
              >
                <span className="flex items-center gap-2 text-[12px]">
                  <Icon className="size-3.5 shrink-0" style={{ color }} aria-hidden="true" />
                  <span className="min-w-0 flex-1 truncate font-medium" title={item.name}>
                    {item.name}
                  </span>
                  <span className="shrink-0 tabular-nums text-muted-foreground">
                    <span className="font-semibold" style={{ color }}>
                      {item.daysLeft < 0 ? 'Expired' : `${item.daysLeft}d`}
                    </span>{' '}
                    / {SCALE}d
                  </span>
                </span>
                <span
                  className="mt-1.5 block h-2 overflow-hidden rounded-full bg-surface-2"
                  role="img"
                  aria-label={`${item.name}: ${left(item)}`}
                >
                  <span
                    className="block h-full rounded-full transition-[width,filter] duration-1000 ease-out group-hover:brightness-110 motion-reduce:transition-none"
                    style={{
                      width: shown ? `${Math.max(runwayWidth(item.daysLeft, SCALE), 2)}%` : '0%',
                      backgroundColor: color,
                    }}
                  />
                </span>
                <span className="mt-1 block text-[10.5px] text-muted-foreground">
                  {item.kind} · expires {date(item.expiresOn)}
                </span>
              </Link>
            </li>
          )
        })}
      </ul>
      {items.length > LIMIT && (
        <p className="text-[11px] text-muted-foreground sm:col-start-2">
          +{items.length - LIMIT} more later in the window
        </p>
      )}
    </div>
  )
}
