import { AlertTriangle, Globe, Network, ShieldCheck } from 'lucide-react'
import type { LucideIcon } from 'lucide-react'
import { cn } from '../../lib/cn'
import { useWatchListSummary } from './api'
import type { WatchListSummary } from './api'

interface Tile {
  label: string
  value: string
  detail: string
  icon: LucideIcon
  tone: string
}

function count(n: number, one: string, many = `${one}s`): string {
  return `${n.toLocaleString('en-IN')} ${n === 1 ? one : many}`
}

/** The four exposure numbers (pure, unit-tested). */
export function exposureTiles(s: WatchListSummary): Tile[] {
  const coverage = s.identifiers > 0 ? Math.round((s.verified / s.identifiers) * 100) : 0
  const urgent = s.openAlerts.critical + s.openAlerts.high
  return [
    {
      label: 'Subdomains found',
      value: s.subdomains.toLocaleString('en-IN'),
      detail: `${s.newSubdomains.toLocaleString('en-IN')} new · ${s.inactiveSubdomains.toLocaleString('en-IN')} inactive`,
      icon: Globe,
      tone: 'text-cyan',
    },
    {
      label: 'Public IP addresses',
      value: s.addresses.toLocaleString('en-IN'),
      detail: `${count(s.networks.length, 'network')} · ${count(s.countries.length, 'country', 'countries')}`,
      icon: Network,
      tone: 'text-violet',
    },
    {
      label: 'Open alerts',
      value: s.openAlerts.total.toLocaleString('en-IN'),
      detail:
        urgent > 0
          ? `${urgent.toLocaleString('en-IN')} critical or high need attention`
          : 'No critical or high alerts',
      icon: AlertTriangle,
      tone: urgent > 0 ? 'text-critical' : 'text-emerald',
    },
    {
      label: 'Monitoring coverage',
      value: `${coverage}%`,
      detail: `${s.verified.toLocaleString('en-IN')} of ${s.identifiers.toLocaleString('en-IN')} identifiers verified`,
      icon: ShieldCheck,
      tone: coverage === 100 ? 'text-emerald' : 'text-amber',
    },
  ]
}

/** Exposure strip under the cards: subdomains, IPs, open alerts and how much is being monitored. */
export function ExposureStrip() {
  const { data } = useWatchListSummary()
  if (!data) return null

  return (
    <section
      aria-label="Exposure"
      className="panel mb-5 grid divide-y divide-border sm:grid-cols-2 sm:divide-y-0 xl:grid-cols-4 xl:divide-x"
    >
      {exposureTiles(data).map((t) => (
        <div key={t.label} className="flex items-center gap-3 px-4 py-3">
          <t.icon className={cn('size-5 shrink-0', t.tone)} aria-hidden="true" />
          <div className="min-w-0">
            <p className="text-[11px] font-medium text-muted-foreground">{t.label}</p>
            <p className="font-display text-xl font-bold tabular-nums">{t.value}</p>
            <p className="truncate text-[11px] text-muted-foreground">{t.detail}</p>
          </div>
        </div>
      ))}
    </section>
  )
}
