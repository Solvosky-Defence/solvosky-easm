import { Download } from 'lucide-react'
import { useCallback, useEffect, useMemo, useState } from 'react'
import { Navigate, useParams } from 'react-router'
import { BarChart, DonutChart, LineChart } from '../../components/charts/Charts'
import type { ChartDatum } from '../../components/charts/Charts'
import { EmptyState, ErrorState } from '../../components/feedback/States'
import { useRowSelection } from '../../components/data-table/selection/use-row-selection'
import { ChartSkeleton, ModulePageSkeleton } from '../../components/ui/Skeleton'
import { Badge } from '../../components/ui/Badge'
import { Button } from '../../components/ui/Button'
import { Panel } from '../../components/ui/Panel'
import { StatCard } from '../../components/ui/StatCard'
import { moduleAccent, moduleIcon } from '../../config/module-icons'
import { findModulePage, useModuleRegistry } from '../../features/catalog/api'
import type { ColumnDefinition } from '../../features/catalog/api'
import { moduleExportUrl } from '../../features/modules/bulk-api'
import { AppMisconfigDetails } from '../../features/modules/AppMisconfigDetails'
import { EvidenceDetails } from '../../features/modules/EvidenceDetails'
import { FindingBulkActions } from '../../features/modules/FindingBulkActions'
import { FindingDrawer } from '../../features/modules/FindingDrawer'
import { FindingEvidence, FindingHistorySection } from '../../features/modules/FindingEvidence'
import { IpTrackingDetails } from '../../features/modules/IpTrackingDetails'
import { TechStackDetails } from '../../features/modules/TechStackDetails'
import { EmailAuthDetails, TRANSPORT_PROTOCOLS } from '../../features/modules/EmailAuthDetails'
import { OpenPortDetails } from '../../features/modules/OpenPortDetails'
import { VulnerabilityDetails } from '../../features/modules/VulnerabilityDetails'
import {
  sortableKeysFor,
  downloadFindingsCsv,
  toActivity,
  toApiSeverity,
  toApiStatus,
  toResultRow,
  useAddFindingComment,
  useChangeFindingStatus,
  useFindingEvents,
  columnFilters,
  useFilterOptions,
  useFindingSummary,
  useFindings,
} from '../../features/modules/findings-api'
import type {
  CountItem,
  FindingParams,
  FindingSummary,
  ScanBrief,
} from '../../features/modules/findings-api'
import { MODULE_PAGE_SIZE, ModuleTable } from '../../features/modules/ModuleTable'
import type { ModuleTableQuery } from '../../features/modules/ModuleTable'
import { movedPage } from '../../features/modules/moved-pages'
import { CommentsDialog, RevealDialog, TextDialog } from '../../features/modules/RowDialogs'
import { filterableColumns } from '../../features/modules/table-filters'
import type {
  ChartSpec,
  ColumnSpec,
  FindingStatus,
  KpiSpec,
  ResultRow,
  Severity,
} from '../../features/modules/types'
import { moduleRisk, riskStyles } from '../../features/modules/risk'
import { hasModule } from '../../features/workspace/access'
import { useMe } from '../../features/workspace/api'
import { moduleView } from '../../features/modules/view-specs'
import { describeError } from '../../lib/api/errors'
import { cn } from '../../lib/cn'
import { formatIst } from '../../lib/datetime'
import { PageHeader } from '../PageHeader'

/**
 * Module sub-page: /app/m/:moduleKey/:subKey – names and status from the registry (SRS FR-DYN-01),
 * layout (cards, charts, table columns) from the module view spec.
 */
export function ModulePage() {
  const { moduleKey, subKey } = useParams()
  const { data: modules, isPending, error, refetch } = useModuleRegistry()
  const me = useMe()

  // Pages that moved to another module (InfraSight → Asset Radar, Admin Portal → Surface Intelligence).
  const moved = movedPage(moduleKey, subKey)
  if (moved) return <Navigate to={moved} replace />

  if (isPending || me.isPending) return <ModulePageSkeleton />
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
      // Remount per page so search and paging do not leak between sub-pages.
      key={`${module.routeKey}/${subModule?.routeKey ?? ''}`}
      moduleKey={module.routeKey}
      moduleCode={module.code}
      moduleName={module.name}
      iconKey={module.iconKey}
      subKey={subModule?.routeKey}
      subCode={subModule?.code}
      subName={subModule?.name}
      apiColumns={subModule?.columns}
      comingSoon={module.status === 'ComingSoon' || subModule?.status === 'ComingSoon'}
      beta={module.status === 'Beta' || subModule?.status === 'Beta'}
      permissions={me.data?.permissions ?? []}
    />
  )
}

function ModuleView({
  moduleKey,
  moduleCode,
  moduleName,
  iconKey,
  subKey,
  subCode,
  subName,
  apiColumns,
  comingSoon,
  beta,
  permissions,
}: {
  moduleKey: string
  moduleCode: string
  moduleName: string
  iconKey: string
  subKey?: string
  subCode?: string
  subName?: string
  apiColumns?: ColumnDefinition[]
  comingSoon: boolean
  beta: boolean
  permissions: string[]
}) {
  const spec = useMemo(
    () => moduleView(moduleKey, subKey, apiColumns),
    [moduleKey, subKey, apiColumns],
  )
  const viewKey = subKey ? `${moduleKey}/${subKey}` : ''
  const ipTracking = viewKey === IP_TRACKING
  const openPorts = viewKey === OPEN_PORTS
  const vulnerabilities = viewKey === VULNERABILITIES
  const evidenceSource = PLAIN_ROWS.has(viewKey)
    ? undefined
    : (EVIDENCE_VIEWS[viewKey] ?? CARD_VIEWS[viewKey] ?? EVIDENCE_SOURCES[moduleKey])
  const accent = moduleAccent(iconKey)
  const title = subName ?? moduleName
  const [openId, setOpenId] = useState<string | null>(null)
  const [dialog, setDialog] = useState<Dialog | null>(null)
  const [actionError, setActionError] = useState<string | null>(null)

  // Every value on this page comes from the findings API (scan results); nothing is made up.
  const live = !comingSoon && !!subCode
  const [tableQuery, setTableQuery] = useState<ModuleTableQuery>({
    search: '',
    status: '',
    severity: '',
    columns: {},
    sort: null,
    page: 1,
    pageSize: MODULE_PAGE_SIZE,
  })
  const [search, setSearch] = useState('')
  useEffect(() => {
    const id = window.setTimeout(() => setSearch(tableQuery.search.trim()), 300)
    return () => window.clearTimeout(id)
  }, [tableQuery.search])

  const params = useMemo<FindingParams>(
    () => ({
      page: tableQuery.page,
      pageSize: tableQuery.pageSize,
      search: search || undefined,
      sort: tableQuery.sort
        ? `${tableQuery.sort.dir === 'desc' ? '-' : ''}${tableQuery.sort.key}`
        : undefined,
      status: tableQuery.status ? toApiStatus(tableQuery.status as FindingStatus) : undefined,
      severity: tableQuery.severity ? toApiSeverity(tableQuery.severity as Severity) : undefined,
      filter: columnFilters(tableQuery.columns),
    }),
    [tableQuery, search],
  )
  const findings = useFindings(moduleCode, subCode ?? '', params, live)
  const summary = useFindingSummary(moduleCode, subCode ?? '', live)
  const filterKeys = useMemo(
    () => filterableColumns(spec.table.columns).map((c) => c.key),
    [spec.table.columns],
  )
  const filterOptions = useFilterOptions(moduleCode, subCode ?? '', filterKeys, live)
  const changeStatus = useChangeFindingStatus()
  const addComment = useAddFindingComment()
  const rows: ResultRow[] = useMemo(
    () => (findings.data?.items ?? []).map(toResultRow),
    [findings.data],
  )

  const canTriage = permissions.includes('findings.status.change')
  const canComment = permissions.includes('findings.comment')
  const canExport = permissions.includes('reports.generate')
  const readOnly = !canTriage
  // Ticked rows for bulk actions; cleared when the sub-module, search or filters change.
  const selectable = live && (canTriage || canExport)
  const selection = useRowSelection(
    JSON.stringify([
      moduleCode,
      subCode,
      params.search,
      params.status,
      params.severity,
      params.filter,
    ]),
  )

  const setStatus = useCallback(
    (id: string, status: FindingStatus) => {
      const row = rows.find((r) => r.id === id)
      const findingId = row ? String(row.findingId ?? '') : ''
      if (!row || row.status === status || !findingId) return
      setActionError(null)
      changeStatus.mutate(
        { id: findingId, status },
        { onError: (e) => setActionError(describeError(e)) },
      )
    },
    [rows, changeStatus],
  )
  const closeDrawer = useCallback(() => setOpenId(null), [])
  const closeDialog = useCallback(() => setDialog(null), [])
  const openRow = rows.find((r) => r.id === openId) ?? null
  const commentCounts = useMemo(
    () => Object.fromEntries(rows.map((r) => [r.id, Number(r.comments ?? 0)])),
    [rows],
  )
  const risk = moduleRisk(rows)
  const subjectOf = (row: ResultRow) => subjectText(row, spec.table.columns)
  const lastScan = live ? summary.data?.lastScan : undefined

  const exportCsv = () => {
    if (!subCode) return
    setActionError(null)
    downloadFindingsCsv(moduleCode, subCode, params).catch((e: unknown) =>
      setActionError(describeError(e)),
    )
  }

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
        description={
          lastScan
            ? `${moduleName} · ${scanLine(lastScan)}`
            : `${moduleName} · Organisation workspace`
        }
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
                title="Highest severity among open results on this page"
              >
                {risk} risk
              </span>
            )}
          </>
        }
        actions={
          <Button
            variant="outline"
            size="sm"
            disabled={!live || !canExport || (findings.data?.totalCount ?? 0) === 0}
            onClick={exportCsv}
            title={
              canExport
                ? 'Download the table as CSV (current search and filters)'
                : 'You do not have permission to export'
            }
          >
            <Download className="size-4" aria-hidden="true" />
            Export CSV
          </Button>
        }
      />

      {actionError && (
        <p
          role="alert"
          className="mb-4 rounded-lg border border-critical/30 bg-critical/10 px-3 py-2 text-xs text-critical"
        >
          {actionError}
        </p>
      )}

      {comingSoon ? (
        <div className="panel">
          <EmptyState
            title="This module is coming soon"
            description="It is listed so you can see the full product. It becomes available in a later release."
          />
        </div>
      ) : findings.error && !findings.data ? (
        <ErrorState error={findings.error} onRetry={() => void findings.refetch()} />
      ) : (
        <div className="space-y-4">
          <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
            {spec.kpis.map((kpi) => (
              <StatCard
                key={kpi.label}
                label={kpi.label}
                value={
                  summary.data && summary.data.total > 0
                    ? measureSummary(kpi, summary.data)
                    : undefined
                }
                description={kpi.hint}
                accent={kpi.accent}
                loading={live && summary.isPending}
              />
            ))}
          </div>

          {spec.charts.length > 0 && (
            <div className={cn('grid gap-4', spec.charts.length > 1 && 'lg:grid-cols-2')}>
              {spec.charts.map((chart) => {
                const data = summaryGroup(summary.data, chart.groupBy, chart.kind)
                return (
                  <Panel key={chart.title} title={chart.title} subtitle={chart.subtitle}>
                    {live && summary.isPending ? (
                      <ChartSkeleton kind={chart.kind} />
                    ) : chart.kind === 'donut' ? (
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
            onReveal={(row, field) => setDialog({ type: 'reveal', row, field })}
            onViewText={(heading, text) => setDialog({ type: 'text', title: heading, text })}
            loading={live && (findings.isPending || findings.isFetching)}
            selection={selectable ? selection : undefined}
            bulkActions={
              selectable && subCode ? (
                <FindingBulkActions
                  selection={selection}
                  canChangeStatus={canTriage}
                  exportUrl={canExport ? moduleExportUrl(moduleCode, subCode) : null}
                  onError={setActionError}
                />
              ) : undefined
            }
            smoothExpand={SMOOTH_DETAILS.has(moduleKey ?? '')}
            renderExpanded={
              openPorts
                ? (row) =>
                    row.findingId ? <OpenPortDetails findingId={String(row.findingId)} /> : null
                : vulnerabilities
                  ? (row) =>
                      row.findingId ? (
                        <VulnerabilityDetails
                          findingId={String(row.findingId)}
                          severity={row.severity}
                        />
                      ) : null
                  : evidenceSource
                    ? (row) =>
                        !row.findingId ? null : ipTracking ? (
                          <IpTrackingDetails findingId={String(row.findingId)} />
                        ) : viewKey === APP_MISCONFIG ? (
                          <AppMisconfigDetails
                            findingId={String(row.findingId)}
                            title={
                              typeof row.finding === 'string' ? row.finding : 'Misconfiguration'
                            }
                          />
                        ) : viewKey === TECH_STACK ? (
                          <TechStackDetails findingId={String(row.findingId)} />
                        ) : viewKey === MAIL_SECURITY ? (
                          <EmailAuthDetails
                            findingId={String(row.findingId)}
                            domain={String(row.domain ?? '')}
                            protocols={TRANSPORT_PROTOCOLS}
                            title="Mail Security Details"
                          />
                        ) : viewKey === EMAIL_SPOOFING ? (
                          <EmailAuthDetails
                            findingId={String(row.findingId)}
                            domain={String(row.domain ?? '')}
                            verdict={
                              typeof row.spoofStatus === 'string' ? row.spoofStatus : undefined
                            }
                          />
                        ) : (
                          <EvidenceDetails
                            findingId={String(row.findingId)}
                            source={evidenceSource}
                            layout={EVIDENCE_VIEWS[viewKey] ? 'table' : 'cards'}
                            impact={
                              viewKey === 'surfacewatch/header-health' &&
                              typeof row.impact === 'string'
                                ? row.impact
                                : undefined
                            }
                          />
                        )
                    : undefined
            }
            emptyTitle="No results yet – they appear after the first scan of your verified identifiers"
            server={{
              total: findings.data?.totalCount ?? 0,
              onQueryChange: setTableQuery,
              sortableKeys: sortableKeysFor(viewKey),
              filterOptions: filterOptions.data,
            }}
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
      >
        {openRow?.findingId ? (
          <>
            <FindingEvidence findingId={String(openRow.findingId)} />
            <FindingHistorySection findingId={String(openRow.findingId)} />
          </>
        ) : null}
      </FindingDrawer>

      {dialog?.type === 'comments' && (
        <LiveCommentsDialog
          row={dialog.row}
          subject={subjectOf(dialog.row)}
          readOnly={!canComment}
          onAdd={async (text) => {
            try {
              await addComment.mutateAsync({ id: String(dialog.row.findingId ?? ''), text })
            } catch (e) {
              // Shown inside the dialog; the typed text is kept.
              throw new Error(describeError(e))
            }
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

/** Comments & History of a live result: history from the API, comments saved through it. */
function LiveCommentsDialog({
  row,
  subject,
  readOnly,
  onAdd,
  onClose,
}: {
  row: ResultRow
  subject: string
  readOnly: boolean
  onAdd: (text: string) => Promise<void>
  onClose: () => void
}) {
  const events = useFindingEvents(String(row.findingId ?? '') || null)
  const activity = useMemo(() => toActivity(events.data ?? []), [events.data])
  return (
    <CommentsDialog
      row={row}
      subject={subject}
      activity={activity}
      readOnly={readOnly}
      onAdd={onAdd}
      onClose={onClose}
    />
  )
}

/** "Last scanned …" line under the page title. */
function scanLine(scan: ScanBrief): string {
  if (scan.status === 'Queued') return 'Scan queued'
  if (scan.status === 'Running') return `Scanning now (${scan.progressPercent}%)`
  const when = formatIst(scan.finishedAt ?? scan.createdAt)
  return scan.status === 'Succeeded'
    ? `Last scanned ${when}`
    : `Last scan ${scan.status.toLowerCase()} ${when}`
}

/** KPI value from the API summary (counts worked out on the server). */
function measureSummary(kpi: KpiSpec, summary: FindingSummary): number {
  const m = kpi.measure
  const group = (key: string) => summary.groups[key] ?? []
  const sum = (items: CountItem[]) => items.reduce((total, item) => total + item.value, 0)
  switch (m.type) {
    case 'count':
      return summary.total
    case 'severity':
      return sum(group('severity').filter((g) => (m.values as string[]).includes(g.name)))
    case 'status':
      return sum(group('status').filter((g) => (m.values as string[]).includes(g.name)))
    case 'distinct':
      return group(m.key).filter((g) => g.name !== 'Unknown').length
    case 'where':
      return sum(group(m.key).filter((g) => g.name === m.equals))
  }
}

/** Modules whose rows open evidence cards when clicked, and how the evidence is described. */
const EVIDENCE_SOURCES: Record<string, string> = {
  mailshield: 'DNS evidence',
}

/** Sub-modules whose rows open evidence cards (card layout): Tech Fingerprint and IP History (Asset Radar). */
const CARD_VIEWS: Record<string, string> = {
  'assetscope/tech-stack': 'Scan evidence',
  'assetscope/historic-ip': 'Scan evidence',
}

/**
 * Sub-modules of other modules whose rows open evidence cards under the row, like Mail Defense and Tech Fingerprint:
 * Header Health (the value found and the value to publish), Subdomain Takeover
 * (CNAME chain, provider, DNS and page result) and WAFlyzer (vendor markers and the blocking test). A long Impact or
 * Issue text opens the same row details instead of a popup.
 */
const EVIDENCE_VIEWS: Record<string, string> = {
  'surfacewatch/header-health': 'Scan evidence',
  'surfacewatch/certpulse': 'Scan evidence',
  'surfacewatch/subdomain-takeover': 'Scan evidence',
  'surfacewatch/waflyzer': 'Scan evidence',
  'reputrac/ip-reputation': 'Reputation evidence',
  'reputrac/domain-reputation': 'Reputation evidence',
  'vulnintel/library-scanner': 'Library evidence',
  'surfacewatch/admin-portal': 'Portal evidence',
  'vulnintel/app-misconfig': 'Misconfiguration evidence',
}

/** Sub-modules whose table row says it all (BIMI Records, SSL Certificates): rows do not open detail cards. */
const PLAIN_ROWS = new Set(['mailshield/bimi-records', 'surfacewatch/certpulse'])

/** IP Tracking rows expand into the host's IP details and history instead of evidence cards. */
const IP_TRACKING = 'assetscope/historic-ip'

/** App Misconfiguration rows expand into the affected address, OWASP category, risk, fix and evidence. */
const APP_MISCONFIG = 'vulnintel/app-misconfig'

/** Tech Fingerprint rows expand into the Technology Breakdown table. */
const TECH_STACK = 'assetscope/tech-stack'

/** Email Spoofing rows expand into one SPF / DMARC / DKIM table. */
const EMAIL_SPOOFING = 'mailshield/email-spoofing'

/** Mail Security rows expand into one MX / STARTTLS / MTA-STS / TLS-RPT table. */
const MAIL_SECURITY = 'mailshield/mail-security'

/** Modules whose row details unfold smoothly: Asset Radar, Email Security, Surface Intelligence and Vulnerability Radar. */
const SMOOTH_DETAILS = new Set(['assetscope', 'mailshield', 'surfacewatch', 'vulnintel'])

/** Open Ports rows expand into every domain on the IP address and the other ports open on it. */
const OPEN_PORTS = 'surfacewatch/open-ports'

/** Vulnerabilities rows expand into what to do, the risk, where the software runs and the sources. */
const VULNERABILITIES = 'vulnintel/vulnerabilities'

function summaryGroup(
  summary: FindingSummary | undefined,
  key: string,
  kind: ChartSpec['kind'] = 'bar',
): ChartDatum[] {
  const data = (summary?.groups[key] ?? []).map((g) => ({ name: g.name, value: g.value }))
  if (kind === 'line') return data.sort((a, b) => a.name.localeCompare(b.name)).slice(-14)
  return key === 'severity'
    ? data.sort((a, b) => severityOrder.indexOf(a.name) - severityOrder.indexOf(b.name))
    : data.sort((a, b) => b.value - a.value).slice(0, 8)
}

type Dialog =
  | { type: 'comments'; row: ResultRow }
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

const severityOrder = ['critical', 'high', 'medium', 'low']
