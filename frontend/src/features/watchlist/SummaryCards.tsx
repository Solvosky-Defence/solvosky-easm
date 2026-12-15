import { Fingerprint, Globe, Layers, Megaphone } from 'lucide-react'
import type { LucideIcon } from 'lucide-react'
import { Skeleton } from '../../components/ui/Skeleton'
import { accentClasses } from '../../config/module-icons'
import { cn } from '../../lib/cn'
import { useWatchListSummary } from './api'
import { breakdown, groupTotal, share, WATCH_LIST_CATEGORIES } from './groups'

const ICONS: Record<(typeof WATCH_LIST_CATEGORIES)[number]['icon'], LucideIcon> = {
  globe: Globe,
  megaphone: Megaphone,
  fingerprint: Fingerprint,
}

function CategoryCard({
  label,
  value,
  detail,
  percent,
  bar,
  tone,
  icon: Icon,
  loading,
}: {
  label: string
  value: number | undefined
  detail: string | undefined
  percent: number
  bar: string
  tone: { text: string; soft: string }
  icon: LucideIcon
  loading: boolean
}) {
  return (
    <div className="panel flex flex-col gap-2 p-4">
      <div className="flex items-center justify-between gap-2">
        <p className={cn('text-[11px] font-semibold uppercase tracking-[0.12em]', tone.text)}>
          {label}
        </p>
        <span className={cn('grid size-8 place-items-center rounded-lg', tone.soft, tone.text)}>
          <Icon className="size-4" aria-hidden="true" />
        </span>
      </div>
      {loading ? (
        <span role="status" className="flex h-9 items-center">
          <span className="sr-only">Loading {label}…</span>
          <Skeleton className="h-7 w-16" />
        </span>
      ) : (
        <p className="font-display text-3xl font-bold tabular-nums">
          {value === undefined ? '—' : value.toLocaleString('en-IN')}
        </p>
      )}
      <div
        role="meter"
        aria-label={`${label}: ${percent}% of all identifiers`}
        aria-valuemin={0}
        aria-valuemax={100}
        aria-valuenow={percent}
        className="h-1.5 overflow-hidden rounded-full bg-surface-2"
      >
        <div
          className={cn('h-full rounded-full transition-[width] duration-700', bar)}
          style={{ width: `${percent}%` }}
        />
      </div>
      <p className="truncate text-[11.5px] text-muted-foreground">{detail ?? ' '}</p>
    </div>
  )
}

/** Total identifiers and how they split into Domains & IPs, Brand & Social, and Identity & BIN. */
export function SummaryCards() {
  const { data, isLoading } = useWatchListSummary()
  const total = data?.identifiers

  return (
    <section
      aria-label="Watch List summary"
      className="mb-5 grid gap-4 sm:grid-cols-2 xl:grid-cols-4"
    >
      <CategoryCard
        label="Total assets"
        value={total}
        detail={
          data &&
          `${data.verified.toLocaleString('en-IN')} active · ${data.pending.toLocaleString('en-IN')} pending · ${data.rejected.toLocaleString('en-IN')} rejected`
        }
        percent={total ? 100 : 0}
        bar="bg-primary"
        tone={{ text: 'text-primary', soft: 'bg-primary/12' }}
        icon={Layers}
        loading={isLoading}
      />
      {WATCH_LIST_CATEGORIES.map((c) => {
        const value = data ? groupTotal(data.groups, c.groups) : undefined
        return (
          <CategoryCard
            key={c.label}
            label={c.label}
            value={value}
            detail={data && breakdown(data.groups, c.groups)}
            percent={share(value ?? 0, total ?? 0)}
            bar={c.bar}
            tone={accentClasses[c.accent]}
            icon={ICONS[c.icon]}
            loading={isLoading}
          />
        )
      })}
    </section>
  )
}
