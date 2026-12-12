import { Globe } from 'lucide-react'
import { Skeleton } from '../../components/ui/Skeleton'
import { cn } from '../../lib/cn'
import { useFindingHistory } from './findings-api'

/** Summary of a host's addresses as stored by the IP Tracking scanner (evidence.profile). */
export interface IpProfile {
  currentIp: string
  previousIp: string | null
  asn: string
  network: string
  location: string
  firstSeen: string | null
  lastChanged: string | null
  totalIps: number
  edge: string | null
  /** Where the host was located before its location last changed (location tracking), when it did. */
  previousLocation: string | null
  /** Day of that change (yyyy-MM-dd). */
  locationChanged: string | null
}

/** One address of the host (evidence.addresses), newest first, current address(es) at the top. */
export interface IpAddressRow {
  ip: string
  location: string
  asn: string | null
  network: string
  firstSeen: string | null
  lastSeen: string | null
  status: string
  tone: string
  sources: string[]
}

/** A host name that pointed to an IP address identifier (evidence.hostnames). */
export interface HostnameRow {
  host: string
  firstSeen: string | null
  lastSeen: string | null
}

const MAX_ADDRESSES = 50
const MONTHS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec']

const text = (value: unknown) => (typeof value === 'string' ? value : null)

/** Reads the profile; anything missing or of the wrong type becomes null (all values shown as plain text). */
export function readProfile(
  evidence: Record<string, unknown> | null | undefined,
): IpProfile | null {
  const raw = evidence?.profile
  if (!raw || typeof raw !== 'object') return null
  const p = raw as Record<string, unknown>
  const currentIp = text(p.currentIp)
  if (!currentIp) return null
  return {
    currentIp,
    previousIp: text(p.previousIp),
    asn: text(p.asn) ?? 'Unknown',
    network: text(p.network) ?? 'Unknown network',
    location: text(p.location) ?? 'Unknown',
    firstSeen: text(p.firstSeen),
    lastChanged: text(p.lastChanged),
    totalIps: typeof p.totalIps === 'number' && Number.isFinite(p.totalIps) ? p.totalIps : 0,
    edge: text(p.edge),
    previousLocation: text(p.previousLocation),
    locationChanged: text(p.locationChanged),
  }
}

export function readAddresses(
  evidence: Record<string, unknown> | null | undefined,
): IpAddressRow[] {
  const raw = evidence?.addresses
  if (!Array.isArray(raw)) return []
  return raw
    .filter((a): a is Record<string, unknown> => !!a && typeof a === 'object')
    .slice(0, MAX_ADDRESSES)
    .map((a) => ({
      ip: text(a.ip) ?? '',
      location: text(a.location) ?? 'Unknown',
      asn: text(a.asn),
      network: text(a.network) ?? 'Unknown network',
      firstSeen: text(a.firstSeen),
      lastSeen: text(a.lastSeen),
      status: text(a.status) ?? '',
      tone: text(a.tone) ?? 'neutral',
      sources: Array.isArray(a.sources)
        ? a.sources.filter((s): s is string => typeof s === 'string').slice(0, 5)
        : [],
    }))
    .filter((a) => a.ip.length > 0)
}

/** "address" for an IP address identifier's row, else "host". */
export function readKind(evidence: Record<string, unknown> | null | undefined): 'address' | 'host' {
  return evidence?.kind === 'address' ? 'address' : 'host'
}

export function readHostnames(evidence: Record<string, unknown> | null | undefined): HostnameRow[] {
  const raw = evidence?.hostnames
  if (!Array.isArray(raw)) return []
  return raw
    .filter((h): h is Record<string, unknown> => !!h && typeof h === 'object')
    .slice(0, MAX_ADDRESSES)
    .map((h) => ({
      host: text(h.host) ?? '',
      firstSeen: text(h.firstSeen),
      lastSeen: text(h.lastSeen),
    }))
    .filter((h) => h.host.length > 0)
}

/** "2026-12-04" → "04 Dec 2026" (dates are calendar days, shown as stored). */
export function formatDay(value: string | null): string {
  const match = value ? /^(\d{4})-(\d{2})-(\d{2})$/.exec(value) : null
  if (!match) return '—'
  const month = MONTHS.at(Number(match[2]) - 1)
  return month ? `${match[3]} ${month} ${match[1]}` : '—'
}

const statusClass: Record<string, string> = {
  good: 'text-emerald',
  bad: 'text-critical',
  warn: 'text-amber',
  neutral: 'text-muted-foreground',
}

/**
 * IP Tracking: expanded row (like Tech Stack) with a host's current address and every address it has used
 * (current DNS, earlier scans, passive DNS) – or, for an IP address identifier, its network and host names.
 */
export function IpTrackingDetails({ findingId }: { findingId: string }) {
  const { data, isLoading, error } = useFindingHistory(findingId)
  const profile = readProfile(data?.evidence)
  const addresses = readAddresses(data?.evidence)
  const isAddress = readKind(data?.evidence) === 'address'
  const hostnames = readHostnames(data?.evidence)

  return (
    <section
      aria-label={isAddress ? 'IP address details' : 'Domain IP details'}
      className="overflow-hidden rounded-xl border border-primary/30 bg-card shadow-sm"
    >
      <header className="flex flex-wrap items-center gap-3 border-b border-primary/20 bg-primary/[0.06] px-4 py-3">
        <span className="grid size-8 shrink-0 place-items-center rounded-lg bg-primary/15 text-primary">
          <Globe className="size-4" aria-hidden="true" />
        </span>
        <div className="min-w-0">
          <h3 className="text-[13px] font-semibold text-foreground">
            {isAddress ? 'IP Address Details' : 'Domain IP Details'}
          </h3>
          <p className="text-[11px] text-muted-foreground">
            {isAddress
              ? 'Network, location and host names seen on this IP'
              : 'Current DNS, earlier scans and passive DNS'}
          </p>
        </div>
        {profile && (
          <span className="ml-auto rounded-full border border-primary/30 bg-primary/10 px-2.5 py-0.5 text-[11px] font-semibold text-primary">
            {isAddress
              ? `${hostnames.length} host name${hostnames.length === 1 ? '' : 's'}`
              : `${profile.totalIps} IP${profile.totalIps === 1 ? '' : 's'} seen`}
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
          <p className="text-[13px] text-muted-foreground">The IP details could not be loaded.</p>
        ) : !profile ? (
          <p className="text-[13px] text-muted-foreground">
            No IP history yet – it appears after the next scan.
          </p>
        ) : (
          <div className="space-y-5">
            {profile.edge && (
              <p className="rounded-lg border border-primary/20 bg-primary/5 px-3 py-2 text-[12px] text-foreground">
                Served through <span className="font-semibold">{profile.edge}</span> – the current
                IP belongs to the CDN/WAF, not to the origin server.
              </p>
            )}

            {isAddress ? (
              <section aria-label="IP summary" className="grid grid-cols-2 gap-2.5 md:grid-cols-3">
                <Stat label="IP address" value={profile.currentIp} mono />
                <Stat label="ASN" value={profile.asn} mono />
                <Stat label="Network owner" value={profile.network} />
                <Stat label="Current location" value={profile.location} />
                <PreviousLocation profile={profile} />
                <Stat label="Host names seen" value={String(hostnames.length)} />
              </section>
            ) : (
              <section aria-label="IP summary" className="grid grid-cols-2 gap-2.5 md:grid-cols-4">
                <Stat label="Current IP" value={profile.currentIp} mono />
                <Stat label="Previous IP" value={profile.previousIp ?? 'None recorded'} mono />
                <Stat label="Current location" value={profile.location} />
                <PreviousLocation profile={profile} />
                <Stat label="ASN" value={profile.asn} mono />
                <Stat label="Network owner" value={profile.network} />
                <Stat label="Total IPs seen" value={String(profile.totalIps)} />
              </section>
            )}

            {isAddress ? (
              <section aria-label="Host names on this IP" className="space-y-3">
                <div className="flex items-baseline justify-between gap-3">
                  <h3 className="flex items-center gap-2 text-[12px] font-semibold uppercase tracking-wider text-foreground before:h-3.5 before:w-1 before:rounded-full before:bg-primary">
                    Host Names on This IP
                  </h3>
                  <span className="text-[11px] text-muted-foreground">Passive DNS</span>
                </div>
                {hostnames.length === 0 ? (
                  <p className="rounded-xl border border-dashed border-border px-4 py-6 text-center text-[12px] text-muted-foreground">
                    No host names recorded for this IP address.
                  </p>
                ) : (
                  <div className="overflow-x-auto rounded-lg border border-border bg-surface">
                    <table className="w-full min-w-[480px] text-left text-[13px]">
                      <thead>
                        <tr className="border-b border-border bg-surface-2/60 text-[12px] text-muted-foreground">
                          <th scope="col" className="px-4 py-2.5 font-medium">
                            Host name
                          </th>
                          <th scope="col" className="px-4 py-2.5 font-medium">
                            Date detected
                          </th>
                        </tr>
                      </thead>
                      <tbody>
                        {hostnames.map((h) => (
                          <tr key={h.host} className="border-b border-border/60 last:border-b-0">
                            <td className="break-all px-4 py-2.5 font-mono text-foreground">
                              {h.host}
                            </td>
                            <td className="whitespace-nowrap px-4 py-2.5 text-foreground">
                              {formatDay(h.firstSeen)}
                            </td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>
                )}
              </section>
            ) : (
              <section aria-label="IP address history" className="space-y-3">
                <div className="flex items-baseline justify-between gap-3">
                  <h3 className="flex items-center gap-2 text-[12px] font-semibold uppercase tracking-wider text-foreground before:h-3.5 before:w-1 before:rounded-full before:bg-primary">
                    IP Address History
                  </h3>
                </div>
                <div className="overflow-x-auto rounded-lg border border-border bg-surface">
                  <table className="w-full min-w-[640px] text-left text-[13px]">
                    <thead>
                      <tr className="border-b border-border bg-surface-2/60 text-[12px] text-muted-foreground">
                        <th scope="col" className="px-4 py-2.5 font-medium">
                          IP address
                        </th>
                        <th scope="col" className="px-4 py-2.5 font-medium">
                          Location
                        </th>
                        <th scope="col" className="px-4 py-2.5 font-medium">
                          Network
                        </th>
                        <th scope="col" className="px-4 py-2.5 font-medium">
                          Date detected
                        </th>
                        <th scope="col" className="px-4 py-2.5 font-medium">
                          Status
                        </th>
                      </tr>
                    </thead>
                    <tbody>
                      {addresses.map((a) => (
                        <tr
                          key={a.ip}
                          className={cn(
                            'border-b border-border/60 last:border-b-0',
                            a.status === 'Current' && 'bg-emerald/5',
                          )}
                          title={
                            a.sources.length > 0 ? `Seen by: ${a.sources.join(', ')}` : undefined
                          }
                        >
                          <td className="whitespace-nowrap px-4 py-2.5">
                            <span className="font-mono text-foreground">{a.ip}</span>
                          </td>
                          <td className="px-4 py-2.5 text-foreground">{a.location}</td>
                          <td className="px-4 py-2.5">
                            <div className="text-foreground">{a.network}</div>
                            {a.asn && (
                              <div className="font-mono text-[11px] text-muted-foreground">
                                {a.asn}
                              </div>
                            )}
                          </td>
                          <td className="whitespace-nowrap px-4 py-2.5 text-foreground">
                            {formatDay(a.firstSeen)}
                          </td>
                          <td
                            className={cn(
                              'whitespace-nowrap px-4 py-2.5 font-medium',
                              statusClass[a.tone] ?? statusClass.neutral,
                            )}
                          >
                            {a.status}
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              </section>
            )}
          </div>
        )}
      </div>
    </section>
  )
}

/** Location tracking: where the host was before its location last changed, and since when it is elsewhere. */
function PreviousLocation({ profile }: { profile: IpProfile }) {
  if (!profile.previousLocation) {
    return <Stat label="Previous location" value="No change recorded" />
  }
  const since = formatDay(profile.locationChanged)
  return (
    <Stat
      label="Previous location"
      value={profile.previousLocation}
      hint={since === '—' ? 'Location changed' : `Changed on ${since}`}
      highlight
    />
  )
}

function Stat({
  label,
  value,
  mono,
  hint,
  highlight,
}: {
  label: string
  value: string
  mono?: boolean
  hint?: string
  /** Marks a change (amber edge), e.g. a new location. */
  highlight?: boolean
}) {
  return (
    <div
      className={cn(
        'min-w-0 rounded-lg border-l-2 bg-surface-2/70 px-3.5 py-2.5',
        highlight ? 'border-amber' : 'border-primary/40',
      )}
    >
      <p className="text-[10px] font-semibold uppercase tracking-wider text-muted-foreground">
        {label}
      </p>
      <p
        className={cn(
          'mt-0.5 truncate text-[14px] font-semibold text-foreground',
          mono && 'font-mono',
        )}
        title={value}
      >
        {value}
      </p>
      {hint && <p className="mt-0.5 truncate text-[11px] font-medium text-amber">{hint}</p>}
    </div>
  )
}
