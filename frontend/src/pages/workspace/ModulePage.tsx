import { Download, FlaskConical, Info } from 'lucide-react'
import { useCallback, useMemo, useState } from 'react'
import { Navigate, useParams } from 'react-router'
import { BarChart, DonutChart, LineChart } from '../../components/charts/Charts'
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
import {
  CommentsDialog,
  RevealDialog,
  TakedownDialog,
  TextDialog,
} from '../../features/modules/RowDialogs'
import { buildSampleRows } from '../../features/modules/sample-data'
import type {
  ChartSpec,
  ColumnSpec,
  FindingStatus,
  KpiSpec,
  ResultRow,
  RowActivity,
} from '../../features/modules/types'
import { moduleRisk, riskStyles } from '../../features/modules/risk'
import { hasModule } from '../../features/workspace/access'
import { useMe } from '../../features/workspace/api'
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
  const me = useMe()

  if (isPending || me.isPending) return <LoadingState />
  if (error) return <ErrorState error={error} onRetry={() => void refetch()} />
  if (me.error) return <ErrorState error={me.error} onRetry={() => void me.refetch()} />

  const { module, subModule } = findModulePage(modules, moduleKey, subKey)
  if (!module || (subKey && !subModule)) {
    return (
      <EmptyState
        title="Page not found"
        description="This module page does not exist or is not available."
      />
    )
  }

  // Typed URL to a module outside the subscription: the API refuses its data too (403 module_disabled).
  if (!hasModule(me.data, module.code)) {
    return (
      <div className="panel">
        <EmptyState
          title="Not part of your subscription"
          description={`${module.name} is not included in your organisation's plan. Ask your SolvoSky contact to add it.`}
        />
      </div>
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
  const [activity, setActivity] = useState<Record<string, RowActivity[]>>({})
  const [openId, setOpenId] = useState<string | null>(null)
  const [dialog, setDialog] = useState<Dialog | null>(null)

  // Real results come from the findings API in Phase F; until then only the preview has rows.
  const rows: ResultRow[] = useMemo(
    () =>
      preview
        ? sampleRows.map((row) => ({ ...row, status: statusOverrides[row.id] ?? row.status }))
        : [],
    [preview, sampleRows, statusOverrides],
  )
  const readOnly = !preview

  const addActivity = useCallback((id: string, entry: Omit<RowActivity, 'at'>) => {
    const at = new Date().toLocaleString('en-IN', { dateStyle: 'medium', timeStyle: 'short' })
    setActivity((current) => ({ ...current, [id]: [...(current[id] ?? []), { ...entry, at }] }))
  }, [])

  const setStatus = useCallback(
    (id: string, status: FindingStatus) => {
      const before = rows.find((r) => r.id === id)?.status
      if (before === status) return
      setStatusOverrides((current) => ({ ...current, [id]: status }))
      addActivity(id, { kind: 'status', text: `Status changed from ${before ?? '—'} to ${status}` })
    },
    [rows, addActivity],
  )
  const closeDrawer = useCallback(() => setOpenId(null), [])
  const closeDialog = useCallback(() => setDialog(null), [])
  const openRow = rows.find((r) => r.id === openId) ?? null
  const commentCounts = useMemo(
    () =>
      Object.fromEntries(
        Object.entries(activity).map(([id, items]) => [
          id,
          items.filter((i) => i.kind === 'comment').length,
        ]),
      ),
    [activity],
  )
  const risk = moduleRisk(rows)
  const subjectOf = (row: ResultRow) => subjectText(row, spec.table.columns)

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
          <>
            {comingSoon ? (
              <Badge tone="warning">Coming soon</Badge>
            ) : beta ? (
              <Badge tone="info">Beta</Badge>
            ) : null}
            {risk && (
              <span
                className={cn(
                  'rounded-md border px-2 py-0.5 text-[10px] font-bold uppercase tracking-wider',
                  riskStyles[risk],
                )}
                title="Highest severity among open results"
              >
                {risk} risk
              </span>
            )}
          </>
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
            <Button variant="outline" size="sm" disabled title="Reports arrive in Phase H">
              <Download className="size-4" aria-hidden="true" />
              Export Report
            </Button>
          </>
        }
      />

      {preview && (
        <p className="mb-4 flex items-center gap-2 rounded-lg border border-amber/30 bg-amber/10 px-3 py-2 text-xs text-amber">
          <Info className="size-3.5 shrink-0" aria-hidden="true" />
          Design preview with fictional sample data (example.com names and documentation IPs).
          Comments and status changes stay on this page only. Not shown in production builds.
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
                const data = groupCount(rows, chart.groupBy, chart.kind)
                return (
                  <Panel key={chart.title} title={chart.title} subtitle={chart.subtitle}>
                    {chart.kind === 'donut' ? (
                      <DonutChart data={data} title={chart.title} />
                    ) : chart.kind === 'line' ? (
                      <LineChart data={data} title={chart.title} />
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
            readOnly={readOnly}
            commentCounts={commentCounts}
            onStatusChange={setStatus}
            onOpen={(row) => setOpenId(row.id)}
            onComments={(row) => setDialog({ type: 'comments', row })}
            onTakedown={
              spec.table.takedown ? (row) => setDialog({ type: 'takedown', row }) : undefined
            }
            onReveal={(row, field) => setDialog({ type: 'reveal', row, field })}
            onViewText={(heading, text) => setDialog({ type: 'text', title: heading, text })}
            emptyTitle="No results yet – they appear after the first scan of your verified identifiers"
          />
        </div>
      )}

      <FindingDrawer
        row={openRow}
        columns={spec.table.columns}
        onClose={closeDrawer}
        onStatusChange={setStatus}
        onComments={(row) => setDialog({ type: 'comments', row })}
        onViewText={(heading, text) => setDialog({ type: 'text', title: heading, text })}
        readOnly={readOnly}
      />

      {dialog?.type === 'comments' && (
        <CommentsDialog
          row={dialog.row}
          subject={subjectOf(dialog.row)}
          activity={activity[dialog.row.id] ?? []}
          readOnly={readOnly}
          onAdd={(text) => addActivity(dialog.row.id, { kind: 'comment', text })}
          onClose={closeDialog}
        />
      )}
      {dialog?.type === 'takedown' && (
        <TakedownDialog
          row={dialog.row}
          subject={subjectOf(dialog.row)}
          onConfirm={(note) => {
            addActivity(dialog.row.id, {
              kind: 'takedown',
              text: `Takedown requested (preview – not sent)${note ? `: ${note}` : ''}`,
            })
            closeDialog()
          }}
          onClose={closeDialog}
        />
      )}
      {dialog?.type === 'text' && (
        <TextDialog title={dialog.title} text={dialog.text} onClose={closeDialog} />
      )}
      {dialog?.type === 'reveal' && (
        <RevealDialog row={dialog.row} field={dialog.field} onClose={closeDialog} />
      )}
    </>
  )
}

type Dialog =
  | { type: 'comments'; row: ResultRow }
  | { type: 'takedown'; row: ResultRow }
  | { type: 'reveal'; row: ResultRow; field: string }
  | { type: 'text'; title: string; text: string }

/** Short label for a row in dialog titles: its first identifying value (domain, IP, name…). */
function subjectText(row: ResultRow, columns: ColumnSpec[]): string {
  const column = columns.find(
    (c) => c.key !== 'id' && ['domain', 'mono', 'monoStrong', 'text', 'masked'].includes(c.kind),
  )
  const value = column ? row[column.key] : undefined
  return value === undefined || value === ''
    ? 'Result'
    : Array.isArray(value)
      ? value.join(', ')
      : String(value)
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

function groupCount(rows: ResultRow[], key: string, kind: ChartSpec['kind'] = 'bar'): ChartDatum[] {
  const counts = new Map<string, number>()
  for (const row of rows) {
    const raw = row[key]
    const values = Array.isArray(raw) ? raw : [String(raw ?? 'Unknown')]
    for (const value of values) counts.set(value, (counts.get(value) ?? 0) + 1)
  }
  const data = [...counts.entries()].map(([name, value]) => ({ name, value }))
  if (kind === 'line') return data.sort((a, b) => a.name.localeCompare(b.name)).slice(-14)
  return key === 'severity'
    ? data.sort((a, b) => severityOrder.indexOf(a.name) - severityOrder.indexOf(b.name))
    : data.sort((a, b) => b.value - a.value).slice(0, 8)
}
