import { Download, FlaskConical, Info } from 'lucide-react'
import { useCallback, useMemo, useState } from 'react'
import { Navigate, useParams } from 'react-router'
import { BarChart, DonutChart } from '../../components/charts/Charts'
import type { ChartDatum } from '../../components/charts/Charts'
import { EmptyState, ErrorState, LoadingState } from '../../components/feedback/States'
import { Badge } from '../../components/ui/Badge'
import { Button } from '../../components/ui/Button'
import { Panel } from '../../components/ui/Panel'
import { StatCard } from '../../components/ui/StatCard'
import { moduleAccent, moduleIcon } from '../../config/module-icons'
import { findModulePage, useModuleRegistry } from '../../features/catalog/api'
import type { ColumnDefinition } from '../../features/catalog/api'
import { FindingDrawer } from '../../features/modules/FindingDrawer'
import { ModuleTable } from '../../features/modules/ModuleTable'
import { buildSampleRows } from '../../features/modules/sample-data'
import type { FindingStatus, KpiSpec, ResultRow } from '../../features/modules/types'
import { moduleView } from '../../features/modules/view-specs'
import { cn } from '../../lib/cn'
import { PageHeader } from '../PageHeader'

/** Sample rows are a development-only design preview; production builds never contain the toggle. */
const PREVIEW_AVAILABLE = import.meta.env.DEV

/**
 * Module sub-page: /app/m/:moduleKey/:subKey – names and status from the registry (SRS FR-DYN-01),
 * layout (cards, charts, table columns) from the module view spec.
 */
export function ModulePage() {
  const { moduleKey, subKey } = useParams()
  const { data: modules, isPending, error, refetch } = useModuleRegistry()

  if (isPending) return <LoadingState />
  if (error) return <ErrorState error={error} onRetry={() => void refetch()} />

  const { module, subModule } = findModulePage(modules, moduleKey, subKey)
  if (!module || (subKey && !subModule)) {
    return (
      <EmptyState
        title="Page not found"
        description="This module page does not exist or is not available."
      />
    )
  }

  const firstSub = module.subModules[0]
  if (!subKey && firstSub) {
    return <Navigate to={`/app/m/${module.routeKey}/${firstSub.routeKey}`} replace />
  }

  return (
    <ModuleView
      // Remount per page so search, paging and preview edits do not leak between sub-pages.
      key={`${module.routeKey}/${subModule?.routeKey ?? ''}`}
      moduleKey={module.routeKey}
      moduleName={module.name}
      iconKey={module.iconKey}
      subKey={subModule?.routeKey}
      subName={subModule?.name}
      apiColumns={subModule?.columns}
      comingSoon={module.status === 'ComingSoon' || subModule?.status === 'ComingSoon'}
      beta={module.status === 'Beta' || subModule?.status === 'Beta'}
    />
  )
}

function ModuleView({
  moduleKey,
  moduleName,
  iconKey,
  subKey,
  subName,
  apiColumns,
  comingSoon,
  beta,
}: {
  moduleKey: string
  moduleName: string
  iconKey: string
  subKey?: string
  subName?: string
  apiColumns?: ColumnDefinition[]
  comingSoon: boolean
  beta: boolean
}) {
  const spec = useMemo(
    () => moduleView(moduleKey, subKey, apiColumns),
    [moduleKey, subKey, apiColumns],
  )
  const accent = moduleAccent(iconKey)
  const title = subName ?? moduleName

  const [preview, setPreview] = useState(PREVIEW_AVAILABLE)
  const sampleRows = useMemo(() => buildSampleRows(spec), [spec])
  const [statusOverrides, setStatusOverrides] = useState<Record<string, FindingStatus>>({})
  const [openId, setOpenId] = useState<string | null>(null)

  // Real results come from the findings API in Phase F; until then only the preview has rows.
  const rows: ResultRow[] = useMemo(
    () =>
      preview
        ? sampleRows.map((row) => ({ ...row, status: statusOverrides[row.id] ?? row.status }))
        : [],
    [preview, sampleRows, statusOverrides],
  )

  const setStatus = useCallback((id: string, status: FindingStatus) => {
    setStatusOverrides((current) => ({ ...current, [id]: status }))
  }, [])
  const closeDrawer = useCallback(() => setOpenId(null), [])
  const openRow = rows.find((r) => r.id === openId) ?? null

  return (
    <>
      <PageHeader
        breadcrumbs={[
          { label: 'SolvoSky', to: '/app' },
          { label: moduleName },
          ...(subName ? [{ label: subName }] : []),
        ]}
        icon={moduleIcon(iconKey)}
        accent={accent}
        title={title}
        description={`${moduleName} · Organisation workspace`}
        badge={
          comingSoon ? (
            <Badge tone="warning">Coming soon</Badge>
          ) : beta ? (
            <Badge tone="info">Beta</Badge>
          ) : undefined
        }
        actions={
          <>
            {PREVIEW_AVAILABLE && (
              <button
                type="button"
                onClick={() => setPreview((v) => !v)}
                aria-pressed={preview}
                className={cn(
                  'inline-flex h-8 items-center gap-1.5 rounded-lg border px-2.5 text-[12px] font-medium transition-colors',
                  preview
                    ? 'border-amber/40 bg-amber/12 text-amber'
                    : 'border-border bg-surface text-muted-foreground hover:bg-accent',
                )}
                title="Development only: fill the page with fictional rows to review the design"
              >
                <FlaskConical className="size-3.5" aria-hidden="true" />
                Sample data {preview ? 'on' : 'off'}
              </button>
            )}
            <Button variant="outline" size="sm" disabled title="Exports arrive in Phase H">
              <Download className="size-4" aria-hidden="true" />
              Export
            </Button>
          </>
        }
      />

      {preview && (
        <p className="mb-4 flex items-center gap-2 rounded-lg border border-amber/30 bg-amber/10 px-3 py-2 text-xs text-amber">
          <Info className="size-3.5 shrink-0" aria-hidden="true" />
          Design preview with fictional sample data (example.com names and documentation IPs). Not
          shown in production builds.
        </p>
      )}

      {comingSoon && !preview ? (
        <div className="panel">
          <EmptyState
            title="This module is coming soon"
            description="It is listed so you can see the full product. It becomes available in a later release."
          />
        </div>
      ) : (
        <div className="space-y-4">
          <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
            {spec.kpis.map((kpi) => (
              <StatCard
                key={kpi.label}
                label={kpi.label}
                value={rows.length > 0 ? measure(kpi, rows) : undefined}
                description={kpi.hint}
                accent={kpi.accent}
              />
            ))}
          </div>

          {spec.charts.length > 0 && (
            <div className={cn('grid gap-4', spec.charts.length > 1 && 'lg:grid-cols-2')}>
              {spec.charts.map((chart) => {
                const data = groupCount(rows, chart.groupBy)
                return (
                  <Panel key={chart.title} title={chart.title} subtitle={chart.subtitle}>
                    {chart.kind === 'donut' ? (
                      <DonutChart data={data} title={chart.title} />
                    ) : (
                      <BarChart data={data} />
                    )}
                  </Panel>
                )
              })}
            </div>
          )}

          <ModuleTable
            spec={spec.table}
            rows={rows}
            readOnly={!preview}
            onStatusChange={setStatus}
            onOpen={(row) => setOpenId(row.id)}
            emptyTitle="No results yet – they appear after the first scan of your verified identifiers"
          />
        </div>
      )}

      <FindingDrawer
        row={openRow}
        columns={spec.table.columns}
        onClose={closeDrawer}
        onStatusChange={setStatus}
        readOnly={!preview}
      />
    </>
  )
}

function measure(kpi: KpiSpec, rows: ResultRow[]): number {
  const m = kpi.measure
  switch (m.type) {
    case 'count':
      return rows.length
    case 'severity':
      return rows.filter((r) => m.values.includes(r.severity)).length
    case 'status':
      return rows.filter((r) => m.values.includes(r.status)).length
    case 'distinct':
      return new Set(rows.map((r) => String(r[m.key] ?? ''))).size
    case 'where':
      return rows.filter((r) => String(r[m.key] ?? '') === m.equals).length
  }
}

const severityOrder = ['critical', 'high', 'medium', 'low', 'info']

function groupCount(rows: ResultRow[], key: string): ChartDatum[] {
  const counts = new Map<string, number>()
  for (const row of rows) {
    const raw = row[key]
    const values = Array.isArray(raw) ? raw : [String(raw ?? 'Unknown')]
    for (const value of values) counts.set(value, (counts.get(value) ?? 0) + 1)
  }
  const data = [...counts.entries()].map(([name, value]) => ({ name, value }))
  return key === 'severity'
    ? data.sort((a, b) => severityOrder.indexOf(a.name) - severityOrder.indexOf(b.name))
    : data.sort((a, b) => b.value - a.value).slice(0, 8)
}
