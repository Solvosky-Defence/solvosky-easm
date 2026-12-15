import { Activity, CalendarClock, CheckCircle2, XCircle } from 'lucide-react'
import { ErrorState } from '../../../components/feedback/States'
import { StatCard } from '../../../components/ui/StatCard'
import { AdminTable } from '../AdminTable'
import type { AdminColumn } from '../AdminTable'
import { formatDateTime } from '../format'
import { StatusBadge } from '../ui'
import { useModuleOptions } from '../use-module-options'
import { useScanSummary } from './history-api'
import type { ModuleScanSummary } from './history-api'

/** "3 min 20 s", "45 s" or "—". */
export function formatSeconds(seconds: number | null | undefined): string {
  if (seconds === null || seconds === undefined) return '—'
  if (seconds < 60) return `${seconds} s`
  const minutes = Math.floor(seconds / 60)
  return `${minutes} min ${String(seconds % 60).padStart(2, '0')} s`
}

/**
 * Organization → Modules: scan history summary – totals by result, scans this month and one line per module.
 * Counts only; alert details stay in the customer workspace.
 */
export function ScanSummaryPanel({ organizationId }: { organizationId: string }) {
  const { data, isLoading, error, refetch } = useScanSummary(organizationId)
  const { nameOf } = useModuleOptions()

  if (error) return <ErrorState error={error} onRetry={() => void refetch()} />

  const columns: AdminColumn<ModuleScanSummary>[] = [
    { key: 'module', header: 'Module', hideable: false, render: (m) => nameOf(m.moduleCode) },
    { key: 'scans', header: 'Scans', render: (m) => m.scans.toLocaleString('en-IN') },
    {
      key: 'results',
      header: 'Succeeded / failed',
      render: (m) => `${m.succeeded.toLocaleString('en-IN')} / ${m.failed.toLocaleString('en-IN')}`,
    },
    {
      key: 'last',
      header: 'Last scan (IST)',
      render: (m) => (m.lastScanAt ? formatDateTime(m.lastScanAt) : '—'),
    },
    {
      key: 'status',
      header: 'Last result',
      render: (m) => (m.lastStatus ? <StatusBadge status={m.lastStatus} /> : '—'),
    },
    { key: 'time', header: 'Average time', render: (m) => formatSeconds(m.averageSeconds) },
    {
      key: 'alerts',
      header: 'Alerts opened / fixed',
      render: (m) =>
        `${m.findingsOpened.toLocaleString('en-IN')} / ${m.findingsResolved.toLocaleString('en-IN')}`,
    },
  ]

  return (
    <section className="space-y-4" aria-label="Scan history summary">
      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <StatCard
          label="Total scans"
          value={data?.total}
          loading={isLoading}
          icon={<Activity className="size-4" aria-hidden="true" />}
          description={data && data.active > 0 ? `${data.active} queued or running` : 'All time'}
        />
        <StatCard
          label="Succeeded"
          accent="emerald"
          value={data?.succeeded}
          loading={isLoading}
          icon={<CheckCircle2 className="size-4" aria-hidden="true" />}
          description={data ? `${data.partial} partial` : undefined}
        />
        <StatCard
          label="Failed"
          accent="critical"
          value={data?.failed}
          loading={isLoading}
          icon={<XCircle className="size-4" aria-hidden="true" />}
          description={data ? `${data.cancelled} cancelled · ${data.skipped} skipped` : undefined}
        />
        <StatCard
          label="This month"
          accent="violet"
          value={data?.thisMonth}
          loading={isLoading}
          icon={<CalendarClock className="size-4" aria-hidden="true" />}
          description={
            data?.lastScanAt ? `Last scan ${formatDateTime(data.lastScanAt)}` : 'No scans yet'
          }
        />
      </div>
      <AdminTable
        rows={data?.modules}
        isLoading={isLoading}
        columns={columns}
        rowKey={(m) => m.moduleCode}
        toolbar={false}
        title="Scans per module"
        subtitle="How often each module was scanned, its latest result and average run time."
        emptyTitle="No scans yet"
      />
    </section>
  )
}
