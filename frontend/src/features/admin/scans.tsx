import { useState } from 'react'
import type { ReactNode } from 'react'
import { AdminTable } from './AdminTable'
import type { AdminColumn } from './AdminTable'
import { isScanActive, useCancelScan, useOrganizations, useScan, useScans } from './api'
import type { ListParams, ScanListItem, ScanStatus, ScanTrigger } from './api'
import { apiMessage, formatDateTime } from './format'
import { SkeletonRows, SkeletonStatusRow } from '../../components/ui/Skeleton'
import { ConfirmModal, Modal, RowButton, Stacked, StatusBadge } from './ui'
import { TableHistoryControls } from './history/TableHistoryControls'
import { useModuleOptions } from './use-module-options'
import { useTableState } from './use-table-state'

// Scan list, progress and steps (AssetScope plan, "CPanel"). Used on the Scans page and an organization's tab.

const STATUSES: ScanStatus[] = [
  'Queued',
  'Running',
  'Succeeded',
  'Partial',
  'Failed',
  'Cancelled',
  'Skipped',
]
const TRIGGERS: ScanTrigger[] = ['Manual', 'Auto', 'Onboarding']

/** Plain-language reasons for skip and failure codes (Application/Scanning ScanSkipReasons, scanner codes). */
const REASONS: Record<string, string> = {
  scanning_disabled_platform: 'Scanning switched off platform-wide',
  organization_cannot_scan:
    'Organization cannot scan (paused, suspended or subscription not active)',
  module_not_in_plan: 'Module not in the subscription',
  module_not_scannable: 'Module has no scanner yet',
  no_verified_identifiers: 'No verified domain, subdomain or IP address to scan',
  daily_manual_limit: 'Daily manual scan limit reached',
  cancelled_before_start: 'Cancelled before it started',
  failed_superseded: 'Failed; a newer scan replaced it',
  scanner_error: 'Unexpected scanner error',
  abandoned: 'Stopped responding (Worker restarted)',
  domain_timeout: 'A domain hit the time limit; partial results saved',
  subdomain_limit_reached: 'Subdomain limit per domain reached',
  address_limit: 'Address limit per domain reached (raise AddressScanMaxHosts to check more)',
  dns_unconfirmed: 'Many names could not be confirmed by DNS',
  registry_dns_disagree: 'Registry and DNS disagree; previous data kept',
}

/** Number at the end of a "prefix_N" note, with the singular or plural noun. */
function counted(code: string, prefix: string, one: string, many = `${one}s`): string {
  const count = Number(code.slice(prefix.length))
  return `${count} ${count === 1 ? one : many}`
}

function oneReason(code: string): string {
  if (REASONS[code]) return REASONS[code]
  if (code.startsWith('source_')) return 'A discovery source did not answer completely'
  if (code.startsWith('sites_not_checked_')) {
    return `${counted(code, 'sites_not_checked_', 'site')} not checked (no answer, blocked, error page or redirect to another site); earlier results kept`
  }
  if (code.startsWith('cdn_addresses_skipped_')) {
    return `${counted(code, 'cdn_addresses_skipped_', 'CDN address', 'CDN addresses')} skipped (shared CDN edge, not your server)`
  }
  if (code.startsWith('cdn_addresses_scanned_')) {
    return `${counted(code, 'cdn_addresses_scanned_', 'CDN address', 'CDN addresses')} scanned (shared CDN edge servers)`
  }
  if (code.startsWith('addresses_answer_all_ports_')) {
    return `${counted(code, 'addresses_answer_all_ports_', 'address', 'addresses')} skipped (answers on every port: firewall or proxy, not real services)`
  }
  if (code.startsWith('addresses_not_checked_')) {
    return `${counted(code, 'addresses_not_checked_', 'address', 'addresses')} not checked (no reputation source answered); earlier results kept`
  }
  if (code.startsWith('blocklists_unavailable_')) {
    return `${counted(code, 'blocklists_unavailable_', 'reputation source')} did not answer (skipped this scan)`
  }
  if (code === 'domain_not_checked') return 'No reputation source answered; earlier result kept'
  if (code === 'urlhaus_off') return 'abuse.ch key not set: URLhaus not checked'
  if (code === 'urlhaus_unavailable') return 'URLhaus did not answer (skipped this scan)'
  if (code === 'phishing_list_unavailable')
    return 'Phishing list could not be downloaded (skipped this scan)'
  if (code === 'abuseipdb_off') return 'AbuseIPDB key not set: blocklists only'
  if (code === 'spamhaus_off') return 'Spamhaus key not set: Spamhaus ZEN not checked'
  if (code === 'abuseipdb_limit')
    return 'AbuseIPDB daily limit reached: blocklists only for the rest'
  if (code === 'no_software_seen')
    return 'No known server software seen yet: run Asset Radar (Tech Fingerprint) and Surface Intelligence (Port Exposure) first'
  if (code.startsWith('versions_hidden_')) {
    return `${counted(code, 'versions_hidden_', 'software product')} without an exact version (cannot be checked)`
  }
  if (code.startsWith('cve_data_unavailable_')) {
    return `CVE data of ${counted(code, 'cve_data_unavailable_', 'software product')} could not be read; earlier results kept`
  }
  if (code.startsWith('cves_capped_')) {
    return `${counted(code, 'cves_capped_', 'less dangerous CVE')} not listed (100 per software and server)`
  }
  if (code.startsWith('libraries_not_checked_')) {
    return `${counted(code, 'libraries_not_checked_', 'library version')} not checked (OSV.dev did not answer); earlier results kept`
  }
  if (code.startsWith('epss_unavailable_')) {
    return `${counted(code, 'epss_unavailable_', 'CVE')} without a chance-of-attack score (FIRST EPSS did not answer)`
  }
  if (code === 'cisa_kev_unavailable')
    return 'CISA list of exploited vulnerabilities could not be read (NVD data used)'
  if (code.startsWith('whois_') || code.startsWith('rdap_')) return 'Registry did not answer'
  return code.replaceAll('_', ' ')
}

/** Plain words for a scan step note; a step can carry several notes joined with ';'. */
export function scanReason(code: string | null | undefined): string {
  if (!code) return '—'
  const parts = code.split(';').filter((part) => part.length > 0)
  if (parts.length === 0) return '—'
  return parts.map(oneReason).join('; ')
}

/** "Retrying" = queued again after an error (the Worker retries after 5 and 10 minutes, then gives up). */
function statusLabel(scan: ScanListItem): string {
  if (scan.status === 'Running' && scan.cancelRequested) return 'Stopping'
  if (scan.status === 'Queued' && scan.errorCode) return 'Retrying'
  return scan.status
}

type Names = { nameOf: (code: string) => string; subNameOf: (code: string) => string }

/** "Surface Intelligence / SSL Certificates": the catalogue's current names, not the internal codes. */
export function moduleLabel(
  scan: Pick<ScanListItem, 'moduleCode' | 'subModuleCode'>,
  { nameOf, subNameOf }: Names,
): string {
  const module = nameOf(scan.moduleCode)
  return scan.subModuleCode ? `${module} / ${subNameOf(scan.subModuleCode)}` : module
}

const STEP_NAMES: Record<string, string> = {
  resolve: 'DNS resolution',
  probe: 'Web probe',
  whois: 'WHOIS lookup',
  address: 'IP lookup',
}

/** A scan step in plain words: a sub-module's current name, "Discovery · crt.sh", or the step's own name. */
export function stepLabel(step: string, subNameOf: (code: string) => string): string {
  if (step.startsWith('discover:')) return `Discovery · ${step.slice('discover:'.length)}`
  return STEP_NAMES[step] ?? subNameOf(step)
}

function Progress({ scan }: { scan: ScanListItem }) {
  return (
    <div className="w-36">
      <div className="h-1.5 overflow-hidden rounded-full bg-surface-2" aria-hidden="true">
        <div
          className="h-full rounded-full bg-primary transition-[width]"
          style={{ width: `${Math.min(100, Math.max(0, scan.progressPercent))}%` }}
        />
      </div>
      <p className="mt-1 text-[11px] tabular-nums text-muted-foreground">
        {scan.progressPercent}% · {scan.targetsDone}/{scan.targetsTotal} targets
      </p>
    </div>
  )
}

export function ScansTable({
  fixed = {},
  showOrg = true,
  title,
  subtitle,
  headerActions,
}: {
  fixed?: ListParams
  showOrg?: boolean
  title?: ReactNode
  subtitle?: ReactNode
  headerActions?: ReactNode
}) {
  const table = useTableState(fixed)
  const { data, isLoading, error, refetch } = useScans(table.params)
  const { data: organizations } = useOrganizations({ pageSize: 100, sort: 'name' })
  const { options: modules, nameOf, subNameOf } = useModuleOptions()
  const cancel = useCancelScan()
  const [openId, setOpenId] = useState<string | null>(null)
  const [confirm, setConfirm] = useState<ScanListItem | null>(null)
  const [actionError, setActionError] = useState<string | null>(null)

  const columns: AdminColumn<ScanListItem>[] = [
    {
      key: 'at',
      header: 'Requested (IST)',
      hideable: false,
      className: 'w-44',
      render: (s) => (
        <Stacked
          main={<span className="tabular-nums">{formatDateTime(s.createdAt)}</span>}
          sub={s.finishedAt ? `Finished ${formatDateTime(s.finishedAt)}` : undefined}
        />
      ),
    },
    ...(showOrg
      ? [
          {
            key: 'org',
            header: 'Organization',
            className: 'w-48',
            render: (s: ScanListItem) => s.organizationName ?? '—',
          },
        ]
      : []),
    {
      key: 'module',
      header: 'Module',
      render: (s) => (
        <Stacked
          main={moduleLabel(s, { nameOf, subNameOf })}
          sub={`${s.trigger}${s.requestedByName ? ` · ${s.requestedByName}` : ''}`}
        />
      ),
    },
    {
      key: 'status',
      header: 'Status',
      render: (s) => <StatusBadge status={statusLabel(s)} />,
    },
    { key: 'progress', header: 'Progress', render: (s) => <Progress scan={s} /> },
    {
      key: 'results',
      header: 'Results',
      render: (s) => (
        <Stacked
          main={`${s.findingsOpened} new findings`}
          sub={`${s.assetsFound} new assets · ${s.findingsResolved} resolved`}
        />
      ),
    },
    {
      key: 'reason',
      header: 'Reason',
      className: 'w-56',
      render: (s) => (
        <span className="text-xs text-muted-foreground">{scanReason(s.errorCode)}</span>
      ),
    },
    {
      key: 'actions',
      header: 'Actions',
      hideable: false,
      render: (s) => (
        <div className="flex gap-1.5">
          <RowButton onClick={() => setOpenId(s.id)}>Steps</RowButton>
          {isScanActive(s.status) && !s.cancelRequested && (
            <RowButton tone="danger" onClick={() => setConfirm(s)}>
              Cancel
            </RowButton>
          )}
        </div>
      ),
    },
  ]

  return (
    <>
      {actionError && (
        <p
          role="alert"
          className="mb-3 rounded-xl border border-critical/30 bg-critical/10 px-4 py-2.5 text-[12.5px] text-critical"
        >
          {actionError}
        </p>
      )}
      <AdminTable
        rows={data?.items}
        total={data?.totalCount}
        table={table}
        isLoading={isLoading}
        error={error}
        onRetry={() => void refetch()}
        columns={columns}
        rowKey={(s) => s.id}
        searchPlaceholder="Search organization or module…"
        filters={[
          { key: 'status', label: 'Status', options: STATUSES },
          { key: 'trigger', label: 'Trigger', options: TRIGGERS },
          {
            key: 'module',
            label: 'Module',
            options: modules.map((m) => ({ value: m.code, label: m.name })),
          },
          ...(showOrg
            ? [
                {
                  key: 'organizationId',
                  label: 'Organization',
                  options: (organizations?.items ?? []).map((o) => ({
                    value: o.id,
                    label: o.name,
                  })),
                },
              ]
            : []),
        ]}
        title={title}
        subtitle={subtitle}
        headerActions={
          <>
            <TableHistoryControls table={table} exportUrl="/admin/scans/export" />
            {headerActions}
          </>
        }
        minWidth={1000}
        emptyTitle="No scans yet"
        emptyDescription="Scans appear here when a domain is verified, a module is set to Auto or someone uses Scan now."
      />
      {openId && <ScanStepsDialog id={openId} onClose={() => setOpenId(null)} />}
      {confirm && (
        <ConfirmModal
          title="Cancel this scan?"
          message={
            confirm.status === 'Queued'
              ? 'The scan has not started yet and is cancelled at once.'
              : 'The scan stops at the next target. Results already saved are kept.'
          }
          confirmLabel="Cancel scan"
          onConfirm={() =>
            cancel.mutate(confirm.id, { onError: (e) => setActionError(apiMessage(e)) })
          }
          onClose={() => setConfirm(null)}
        />
      )}
    </>
  )
}

export function ScanStepsDialog({ id, onClose }: { id: string; onClose: () => void }) {
  const { data, isLoading, error } = useScan(id)
  const { nameOf, subNameOf } = useModuleOptions()
  const scan = data?.scan

  return (
    <Modal
      wide
      title={scan ? `Scan · ${moduleLabel(scan, { nameOf, subNameOf })}` : 'Scan'}
      description={
        scan
          ? `${scan.organizationName ?? ''} · ${scan.status} · ${scan.progressPercent}% · requested ${formatDateTime(scan.createdAt)}`
          : undefined
      }
      onClose={onClose}
      error={error ? apiMessage(error) : null}
    >
      {isLoading && (
        <table className="w-full text-left text-xs">
          <tbody>
            <SkeletonStatusRow columns={6} label="Loading steps…" />
            <SkeletonRows columns={6} rows={6} cellClassName="py-2 pr-3" />
          </tbody>
        </table>
      )}
      {scan?.errorCode && (
        <p className="rounded-lg border border-border bg-surface-2 px-3 py-2 text-xs">
          {scanReason(scan.errorCode)}
        </p>
      )}
      {data && data.steps.length === 0 && (
        <p className="text-sm text-muted-foreground">No steps recorded yet.</p>
      )}
      {data && data.steps.length > 0 && (
        <table className="w-full text-left text-xs">
          <thead className="text-[10px] uppercase tracking-wider text-muted-foreground">
            <tr>
              <th className="py-1.5 pr-3">Time</th>
              <th className="py-1.5 pr-3">Step</th>
              <th className="py-1.5 pr-3">Target</th>
              <th className="py-1.5 pr-3">Status</th>
              <th className="py-1.5 pr-3 text-right">Items</th>
              <th className="py-1.5 text-right">Duration</th>
            </tr>
          </thead>
          <tbody>
            {data.steps.map((step, index) => (
              <tr key={`${step.at}-${index}`} className="border-t border-border/60 align-top">
                <td className="py-1.5 pr-3 tabular-nums text-muted-foreground">
                  {formatDateTime(step.at)}
                </td>
                <td className="py-1.5 pr-3" title={step.step}>
                  {stepLabel(step.step, subNameOf)}
                </td>
                <td className="py-1.5 pr-3 font-mono">{step.target}</td>
                <td className="py-1.5 pr-3">
                  <StatusBadge status={step.status} />
                  {step.errorCode && (
                    <p className="mt-0.5 text-[11px] text-muted-foreground">
                      {scanReason(step.errorCode)}
                    </p>
                  )}
                </td>
                <td className="py-1.5 pr-3 text-right tabular-nums">{step.items}</td>
                <td className="py-1.5 text-right tabular-nums">
                  {(step.durationMs / 1000).toFixed(1)} s
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </Modal>
  )
}
