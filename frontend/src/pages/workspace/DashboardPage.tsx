import { ArrowUpRight, Download, Globe2 } from 'lucide-react'
import { Link } from 'react-router'
import { ErrorState } from '../../components/feedback/States'
import { Skeleton, SkeletonGroup } from '../../components/ui/Skeleton'
import { Badge } from '../../components/ui/Badge'
import { Button } from '../../components/ui/Button'
import { Panel } from '../../components/ui/Panel'
import { accentClasses, moduleAccent, moduleIcon } from '../../config/module-icons'
import type { Accent } from '../../config/module-icons'
import { useMe, useWorkspaceModules } from '../../features/workspace/api'
import { cn } from '../../lib/cn'
import { PageHeader } from '../PageHeader'

// Severity tiles of the Security Overview. Counts arrive with the findings API (Phase F);
// until then the tiles show a dash – never sample numbers.
const severityTiles: { label: string; accent: Accent; className: string }[] = [
  { label: 'Critical', accent: 'critical', className: 'text-critical' },
  { label: 'High', accent: 'high', className: 'text-high' },
  { label: 'Medium', accent: 'amber', className: 'text-medium' },
  { label: 'Low', accent: 'cyan', className: 'text-low' },
  { label: 'Info', accent: 'primary', className: 'text-info' },
]

export function DashboardPage() {
  const { data: modules, isPending, error, refetch } = useWorkspaceModules()
  const { data: me } = useMe()
  const organization = me?.organization

  return (
    <>
      <PageHeader
        title={organization ? `${organization.name} — Security Posture` : 'Security Posture'}
        description={[organization?.rootDomain, 'last scan: not yet run']
          .filter(Boolean)
          .join(' · ')}
        actions={
          <Button variant="outline" size="sm" disabled title="Reports arrive in Phase H">
            <Download className="size-4" aria-hidden="true" />
            Export Report
          </Button>
        }
      />

      <div className="grid gap-4 xl:grid-cols-[320px_minmax(0,1fr)]">
        <Panel title="Security Posture" subtitle="Overall rating (0–100)">
          <PostureGauge score={undefined} />
        </Panel>

        <Panel title="Security Overview" subtitle="Open findings by severity">
          <div className="grid gap-3 sm:grid-cols-3 lg:grid-cols-6">
            <div className="rounded-lg border border-border bg-surface-2 p-3 sm:col-span-3 lg:col-span-1">
              <p className="text-[10px] font-semibold uppercase tracking-[0.14em] text-muted-foreground">
                Rating
              </p>
              <p className="mt-1 font-display text-2xl font-bold text-muted-foreground">—</p>
            </div>
            {severityTiles.map((tile) => (
              <div key={tile.label} className="rounded-lg border border-border bg-surface-2 p-3">
                <p
                  className={cn(
                    'text-[10px] font-semibold uppercase tracking-[0.14em]',
                    accentClasses[tile.accent].text,
                  )}
                >
                  {tile.label}
                </p>
                <p className={cn('mt-1 font-mono text-2xl font-semibold', tile.className)}>—</p>
              </div>
            ))}
          </div>
          <p className="mt-3 text-xs text-muted-foreground">
            Counts appear after the first scan of your verified identifiers.
          </p>
        </Panel>
      </div>

      <Panel
        className="mt-4"
        title="Global Threat Map"
        subtitle="Where your exposed assets and threats are located"
      >
        <div className="grid min-h-48 place-items-center rounded-lg border border-dashed border-border bg-surface-2/50 text-center">
          <div className="space-y-2">
            <Globe2 className="mx-auto size-8 text-cyan" aria-hidden="true" />
            <p className="text-sm text-muted-foreground">Planned for Phase F</p>
          </div>
        </div>
      </Panel>

      <h2 className="mb-3 mt-6 text-[10px] font-semibold uppercase tracking-[0.16em] text-muted-foreground">
        Security modules
      </h2>
      {isPending && (
        <SkeletonGroup
          label="Loading modules…"
          className="grid gap-3 sm:grid-cols-2 xl:grid-cols-3"
        >
          {[0, 1, 2, 3, 4, 5].map((i) => (
            <div key={i} className="panel flex flex-col gap-3 p-4" aria-hidden="true">
              <div className="flex items-center gap-3">
                <Skeleton className="size-9 rounded-lg" />
                <Skeleton className="h-4 w-32" />
              </div>
              <Skeleton className="h-3 w-full" />
              <Skeleton className="h-3 w-3/4" />
            </div>
          ))}
        </SkeletonGroup>
      )}
      {error && <ErrorState error={error} onRetry={() => void refetch()} />}
      <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-3">
        {modules?.map((module) => {
          const Icon = moduleIcon(module.iconKey)
          const colors = accentClasses[moduleAccent(module.iconKey)]
          const firstPage = module.subModules[0]
          const to = firstPage
            ? `/app/m/${module.routeKey}/${firstPage.routeKey}`
            : `/app/m/${module.routeKey}`
          return (
            <Link
              key={module.code}
              to={to}
              className="panel group flex flex-col gap-3 p-4 transition-colors hover:border-primary/50"
            >
              <div className="flex items-center gap-3">
                <span
                  className={cn(
                    'grid size-9 shrink-0 place-items-center rounded-lg border border-border',
                    colors.soft,
                  )}
                >
                  <Icon className={cn('size-4', colors.text)} aria-hidden="true" />
                </span>
                <span className="min-w-0 flex-1 truncate font-display font-semibold">
                  {module.name}
                </span>
                {module.status === 'ComingSoon' ? (
                  <Badge>Soon</Badge>
                ) : (
                  <ArrowUpRight
                    className="size-4 text-muted-foreground transition-colors group-hover:text-foreground"
                    aria-hidden="true"
                  />
                )}
              </div>
              {module.description && (
                <p className="line-clamp-2 text-[13px] text-muted-foreground">
                  {module.description}
                </p>
              )}
            </Link>
          )
        })}
      </div>
    </>
  )
}

/** Half-circle gauge. Without a score it shows the empty track and a clear "no data" label. */
function PostureGauge({ score }: { score: number | undefined }) {
  const radius = 80
  const length = Math.PI * radius
  const value = score === undefined ? 0 : Math.min(100, Math.max(0, score))
  const color =
    value >= 80
      ? 'var(--emerald)'
      : value >= 60
        ? 'var(--amber)'
        : value >= 40
          ? 'var(--high)'
          : 'var(--critical)'

  return (
    <div className="flex flex-col items-center">
      <svg viewBox="0 0 200 116" className="w-full max-w-[240px]" role="img" aria-label="Score">
        <title>
          {score === undefined ? 'Security score: not available yet' : `Security score ${value}`}
        </title>
        <path
          d="M20 100 A80 80 0 0 1 180 100"
          fill="none"
          stroke="var(--surface-2)"
          strokeWidth="14"
          strokeLinecap="round"
        />
        {score !== undefined && (
          <path
            d="M20 100 A80 80 0 0 1 180 100"
            fill="none"
            stroke={color}
            strokeWidth="14"
            strokeLinecap="round"
            strokeDasharray={`${(value / 100) * length} ${length}`}
          />
        )}
        <text
          x="100"
          y="92"
          textAnchor="middle"
          className="fill-foreground font-display text-[34px] font-bold"
        >
          {score === undefined ? '—' : value}
        </text>
      </svg>
      <p className="text-xs text-muted-foreground">
        {score === undefined ? 'Awaiting first scan' : 'Out of 100'}
      </p>
    </div>
  )
}
