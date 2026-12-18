import { ArrowLeft, CreditCard, Globe, Mail, Server, Smartphone, Tag, Users } from 'lucide-react'
import type { LucideIcon } from 'lucide-react'
import { Link } from 'react-router'
import { cn } from '../../../lib/cn'
import type { WatchListItem } from '../../workspace/api'
import { formatDay } from '../format'
import type { AssetIcon } from './asset-types'

const ICONS: Record<AssetIcon, LucideIcon> = {
  globe: Globe,
  server: Server,
  card: CreditCard,
  users: Users,
  phone: Smartphone,
  mail: Mail,
  tag: Tag,
}

const STATUS: Record<WatchListItem['status'], { text: string; tone: string }> = {
  Verified: { text: 'Monitoring active', tone: 'text-emerald' },
  Pending: { text: 'Waiting for verification', tone: 'text-amber' },
  Rejected: { text: 'Not monitored', tone: 'text-critical' },
}

/** Name, type, monitoring state and dates of one Watch List asset. */
export function AssetHeader({
  item,
  icon,
  subtitle,
  lastScan,
}: {
  item: WatchListItem
  icon: AssetIcon
  subtitle: string
  /** Latest scan of the asset (its own, else the latest organisation-wide scan that covered it). */
  lastScan?: string | null
}) {
  const Icon = ICONS[icon]
  const status = STATUS[item.status]

  return (
    <header className="mb-5">
      <Link
        to="/app/ops/watch-list"
        className="mb-4 inline-flex items-center gap-1.5 text-[12.5px] text-muted-foreground hover:text-foreground"
      >
        <ArrowLeft className="size-4" aria-hidden="true" />
        Back to Asset Radar
      </Link>
      <div className="flex items-start gap-4">
        <span className="grid size-14 shrink-0 place-items-center rounded-2xl border border-border bg-surface-2 text-primary">
          <Icon className="size-6" aria-hidden="true" />
        </span>
        <div className="min-w-0">
          <h1 className="break-all font-display text-2xl font-bold">{item.value}</h1>
          <p className="mt-1 flex flex-wrap items-center gap-x-2 text-[13px] text-muted-foreground">
            {item.typeName}
            <span aria-hidden="true">·</span>
            <span className={cn('inline-flex items-center gap-1.5 font-medium', status.tone)}>
              <span className="size-1.5 rounded-full bg-current" aria-hidden="true" />
              {status.text}
            </span>
            <span aria-hidden="true">·</span>
            {subtitle}
          </p>
          <p className="mt-0.5 text-[12.5px] text-muted-foreground">
            First added: {formatDay(item.submittedAt)}
            {' · '}Last scan: {lastScan ? formatDay(lastScan) : 'not yet'}
          </p>
        </div>
      </div>
    </header>
  )
}
