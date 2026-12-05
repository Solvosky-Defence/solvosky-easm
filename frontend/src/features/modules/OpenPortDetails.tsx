import { Network, Search } from 'lucide-react'
import { useMemo, useState } from 'react'
import { Badge, severityTone } from '../../components/ui/Badge'
import { Skeleton } from '../../components/ui/Skeleton'
import { cn } from '../../lib/cn'
import { useFindingHistory } from './findings-api'

/** Another port open on the same IP address (evidence.detail.openPorts). */
export interface OpenPortPeer {
  port: number
  service: string
  risk: string
}

/** What the Open Ports scanner stored for the expanded row (evidence.detail). */
export interface OpenPortDetail {
  ip: string
  port: number
  service: string
  protocol: string
  identified: string
  banner: string | null
  risk: string
  hosts: string[]
  totalHosts: number
  openPorts: OpenPortPeer[]
}

const MAX_HOSTS = 500
const MAX_PEERS = 100
const RISKS = new Set(['Critical', 'High', 'Medium', 'Low'])

const text = (value: unknown) => (typeof value === 'string' ? value : null)
const port = (value: unknown) =>
  typeof value === 'number' && Number.isInteger(value) && value > 0 && value < 65536 ? value : null
const risk = (value: unknown) => {
  const r = text(value)
  return r && RISKS.has(r) ? r : 'Medium'
}

/** Reads evidence.detail; anything missing or of the wrong type is dropped (all values shown as plain text). */
export function readOpenPortDetail(
  evidence: Record<string, unknown> | null | undefined,
): OpenPortDetail | null {
  const raw = evidence?.detail
  if (!raw || typeof raw !== 'object') return null
  const d = raw as Record<string, unknown>
  const ip = text(d.ip)
  const p = port(d.port)
  if (!ip || p === null) return null
  const hosts = Array.isArray(d.hosts)
    ? [...new Set(d.hosts.filter((h): h is string => typeof h === 'string' && h.length > 0))].slice(
        0,
        MAX_HOSTS,
      )
    : []
  const openPorts = Array.isArray(d.openPorts)
    ? d.openPorts
        .filter((o): o is Record<string, unknown> => !!o && typeof o === 'object')
        .map((o) => ({
          port: port(o.port),
          service: text(o.service) ?? 'Unknown',
          risk: risk(o.risk),
        }))
        .filter((o): o is OpenPortPeer => o.port !== null)
        .slice(0, MAX_PEERS)
    : []
  const total = typeof d.totalHosts === 'number' && Number.isFinite(d.totalHosts) ? d.totalHosts : 0
  return {
    ip,
    port: p,
    service: text(d.service) ?? 'Unknown',
    protocol: text(d.protocol) ?? 'TCP',
    identified: text(d.identified) ?? 'By port',
    banner: text(d.banner),
    risk: risk(d.risk),
    hosts,
    totalHosts: Math.max(total, hosts.length),
    openPorts,
  }
}

const riskText: Record<string, string> = {
  Critical: 'text-critical',
  High: 'text-high',
  Medium: 'text-amber',
  Low: 'text-muted-foreground',
}

/**
 * Open Ports: expanded row with the address and port, how the service was identified, every host name that
 * points to the address (one row each, searchable) and the other ports open on the same address.
 */
export function OpenPortDetails({ findingId }: { findingId: string }) {
  const { data, isLoading, error } = useFindingHistory(findingId)
  const detail = readOpenPortDetail(data?.evidence)
  const [query, setQuery] = useState('')
  const hosts = useMemo(() => {
    const q = query.trim().toLowerCase()
    const all = detail?.hosts ?? []
    return q ? all.filter((h) => h.toLowerCase().includes(q)) : all
  }, [detail, query])

  return (
    <section
      aria-label="Open port details"
      className="overflow-hidden rounded-xl border border-primary/30 bg-card shadow-sm"
    >
      <header className="flex flex-wrap items-center gap-3 border-b border-primary/20 bg-primary/[0.06] px-4 py-3">
        <span className="grid size-8 shrink-0 place-items-center rounded-lg bg-primary/15 text-primary">
          <Network className="size-4" aria-hidden="true" />
        </span>
        <div className="min-w-0">
          <h3 className="text-[13px] font-semibold text-foreground">Open Port Details</h3>
          <p className="text-[11px] text-muted-foreground">
            Every domain that points to this IP address and the ports open on it
          </p>
        </div>
        {detail && (
          <span className="ml-auto rounded-full border border-primary/30 bg-primary/10 px-2.5 py-0.5 text-[11px] font-semibold text-primary">
            {detail.totalHosts} domain{detail.totalHosts === 1 ? '' : 's'}
          </span>
        )}
      </header>
      <div className="p-4">
        {isLoading ? (
          <div className="space-y-4">
            <div className="grid grid-cols-2 gap-2.5 md:grid-cols-3">
              {Array.from({ length: 6 }, (_, i) => (
                <Skeleton key={i} className="h-[58px] w-full" />
              ))}
            </div>
            <Skeleton className="h-40 w-full" />
          </div>
        ) : error ? (
          <p className="text-[13px] text-muted-foreground">The port details could not be loaded.</p>
        ) : !detail ? (
          <p className="text-[13px] text-muted-foreground">
            No details yet – they appear after the next scan.
          </p>
        ) : (
          <div className="space-y-5">
            <section aria-label="Port summary" className="grid grid-cols-2 gap-2.5 md:grid-cols-3">
              <Stat label="IP address" value={detail.ip} mono />
              <Stat label="Port / protocol" value={`${detail.port} / ${detail.protocol}`} mono />
              <Stat label="Service" value={detail.service} />
              <Stat
                label="Identified"
                value={
                  detail.identified === 'Verified' ? 'Confirmed by the service' : 'By port number'
                }
              />
              <Stat label="Risk level" value={detail.risk} className={riskText[detail.risk]} />
              <Stat label="Domains on this IP" value={String(detail.totalHosts)} />
            </section>

            {detail.banner && (
              <p className="rounded-lg border border-border bg-surface-2/60 px-3 py-2 text-[12px] text-muted-foreground">
                Service greeting:{' '}
                <span className="break-all font-mono text-foreground">{detail.banner}</span>
              </p>
            )}

            {detail.openPorts.length > 1 && (
              <section aria-label="Open ports on this IP" className="space-y-2">
                <SectionTitle>Open Ports on This IP</SectionTitle>
                <div className="flex flex-wrap gap-1.5">
                  {detail.openPorts.map((o) => (
                    <span
                      key={o.port}
                      className={cn(
                        'inline-flex items-center gap-1.5 rounded-md border px-2 py-1 text-[11.5px]',
                        o.port === detail.port
                          ? 'border-primary/50 bg-primary/10'
                          : 'border-border bg-surface-2/60',
                      )}
                    >
                      <span className="font-mono font-semibold text-foreground">{o.port}</span>
                      <span className="text-muted-foreground">{o.service}</span>
                      <span className={cn('text-[10px] font-semibold', riskText[o.risk])}>
                        {o.risk}
                      </span>
                    </span>
                  ))}
                </div>
              </section>
            )}

            <section aria-label="Domains on this IP" className="space-y-3">
              <div className="flex flex-wrap items-center justify-between gap-3">
                <SectionTitle>Domains on This IP</SectionTitle>
                {detail.hosts.length > 8 && (
                  <label className="relative">
                    <span className="sr-only">Search domains</span>
                    <Search
                      className="pointer-events-none absolute left-2.5 top-1/2 size-3.5 -translate-y-1/2 text-muted-foreground"
                      aria-hidden="true"
                    />
                    <input
                      type="search"
                      value={query}
                      maxLength={253}
                      onChange={(e) => setQuery(e.target.value)}
                      placeholder="Search domain…"
                      className="h-8 w-56 rounded-lg border border-border bg-surface pl-8 pr-3 text-[12px] text-foreground outline-none focus:border-primary/50"
                    />
                  </label>
                )}
              </div>
              {detail.hosts.length === 0 ? (
                <p className="rounded-xl border border-dashed border-border px-4 py-6 text-center text-[12px] text-muted-foreground">
                  No domain points to this IP address (it was added as an IP address identifier).
                </p>
              ) : (
                <div className="max-h-[420px] overflow-auto rounded-lg border border-border bg-surface">
                  <table className="w-full min-w-[720px] text-left text-[13px]">
                    <thead className="sticky top-0 bg-surface-2">
                      <tr className="border-b border-border text-[12px] text-muted-foreground">
                        {[
                          '#',
                          'Domain',
                          'IP address',
                          'Port',
                          'Service',
                          'Protocol',
                          'Risk level',
                        ].map((h) => (
                          <th key={h} scope="col" className="px-4 py-2.5 font-medium">
                            {h}
                          </th>
                        ))}
                      </tr>
                    </thead>
                    <tbody>
                      {hosts.map((host) => (
                        <tr key={host} className="border-b border-border/60 last:border-b-0">
                          <td className="px-4 py-2.5 font-mono text-[11px] text-muted-foreground">
                            {detail.hosts.indexOf(host) + 1}
                          </td>
                          <td className="break-all px-4 py-2.5 font-mono text-foreground">
                            {host}
                          </td>
                          <td className="whitespace-nowrap px-4 py-2.5 font-mono text-foreground">
                            {detail.ip}
                          </td>
                          <td className="px-4 py-2.5 font-mono font-semibold text-foreground">
                            {detail.port}
                          </td>
                          <td className="px-4 py-2.5 text-foreground">{detail.service}</td>
                          <td className="px-4 py-2.5 text-muted-foreground">{detail.protocol}</td>
                          <td className="px-4 py-2.5">
                            <Badge tone={severityTone(detail.risk)} dot>
                              {detail.risk}
                            </Badge>
                          </td>
                        </tr>
                      ))}
                      {hosts.length === 0 && (
                        <tr>
                          <td
                            colSpan={7}
                            className="px-4 py-6 text-center text-[12px] text-muted-foreground"
                          >
                            No domain matches “{query}”.
                          </td>
                        </tr>
                      )}
                    </tbody>
                  </table>
                </div>
              )}
              {detail.totalHosts > detail.hosts.length && (
                <p className="text-[11px] text-muted-foreground">
                  Showing the first {detail.hosts.length} of {detail.totalHosts} domains.
                </p>
              )}
            </section>
          </div>
        )}
      </div>
    </section>
  )
}

function SectionTitle({ children }: { children: string }) {
  return (
    <h3 className="flex items-center gap-2 text-[12px] font-semibold uppercase tracking-wider text-foreground before:h-3.5 before:w-1 before:rounded-full before:bg-primary">
      {children}
    </h3>
  )
}

function Stat({
  label,
  value,
  mono,
  className,
}: {
  label: string
  value: string
  mono?: boolean
  className?: string
}) {
  return (
    <div className="min-w-0 rounded-lg border-l-2 border-primary/40 bg-surface-2/70 px-3.5 py-2.5">
      <p className="text-[10px] font-semibold uppercase tracking-wider text-muted-foreground">
        {label}
      </p>
      <p
        className={cn(
          'mt-0.5 truncate text-[14px] font-semibold text-foreground',
          mono && 'font-mono',
          className,
        )}
        title={value}
      >
        {value}
      </p>
    </div>
  )
}
