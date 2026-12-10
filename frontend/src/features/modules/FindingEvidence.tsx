import { FactsSkeleton, Skeleton } from '../../components/ui/Skeleton'
import { formatLocal } from '../../lib/datetime'
import { changedFields, useFinding, useFindingHistory } from './findings-api'
import type { AssetChange, AssetEvidence, WhoisEvidence } from './findings-api'

/**
 * Evidence behind a result (View dialog): DNS records and the HTTP probe of a subdomain, or the registration
 * record of a domain. All values are shown as plain text.
 */
export function FindingEvidence({ findingId }: { findingId: string }) {
  const { data, isLoading, error } = useFinding(findingId)

  if (isLoading) {
    return (
      <section className="border-t border-border px-5 py-3">
        <Skeleton className="mb-2 h-2.5 w-20" />
        <FactsSkeleton rows={7} />
      </section>
    )
  }
  if (error || !data) return null

  return (
    <section className="border-t border-border px-5 py-3">
      <h3 className="mb-1 text-[10px] font-semibold uppercase tracking-wider text-muted-foreground">
        Evidence
      </h3>
      <dl className="divide-y divide-border/60">
        <Fact label="First seen" value={formatLocal(data.row.firstSeenAt)} />
        <Fact label="Last seen" value={formatLocal(data.row.lastSeenAt)} />
        {data.statusChangedAt && (
          <Fact
            label="Status set"
            value={`${formatLocal(data.statusChangedAt)}${data.statusChangedByName ? ` by ${data.statusChangedByName}` : data.autoResolvedAt ? ' automatically' : ''}`}
          />
        )}
        {data.whois ? <WhoisFacts whois={data.whois} /> : <AssetFacts asset={data.asset} />}
      </dl>
    </section>
  )
}

const MAX_CHANGES_SHOWN = 20

const fieldLabels: Record<string, string> = {
  resolving: 'Resolves',
  addresses: 'Addresses',
  cname: 'CNAME chain',
  wildcard: 'Wildcard DNS',
  danglingCname: 'Dangling CNAME',
  nonPublicAddress: 'Private address',
  http: 'HTTP',
  https: 'HTTPS',
  httpsRedirect: 'HTTPS redirect',
  title: 'Page title',
  server: 'Server',
  probeError: 'Web error',
  registrar: 'Registrar',
  registrarIanaId: 'Registrar IANA ID',
  registeredAt: 'Registered',
  updatedAt: 'Registry update',
  expiresAt: 'Expires',
  status: 'Registry status',
  nameServers: 'Name servers',
  privacy: 'WHOIS privacy',
  dnssec: 'DNSSEC',
}

function showValue(field: string, value: unknown): string {
  if (value === null || value === undefined || (Array.isArray(value) && value.length === 0))
    return '—'
  if (Array.isArray(value)) return value.map(String).join(', ')
  if (typeof value === 'boolean') return value ? 'Yes' : 'No'
  if (typeof value === 'string' && field.endsWith('At')) return formatLocal(value) || value
  if (typeof value === 'object') return JSON.stringify(value)
  return String(value)
}

/**
 * Data history (1 year): how many scans saw the result and what changed on its asset, scan by scan
 * (e.g. an IP address or the registrar). Values are plain text.
 */
export function FindingHistorySection({ findingId }: { findingId: string }) {
  const { data, isLoading, error } = useFindingHistory(findingId)

  if (isLoading) {
    return (
      <section className="border-t border-border px-5 py-3">
        <Skeleton className="mb-2 h-2.5 w-24" />
        <FactsSkeleton rows={3} />
      </section>
    )
  }
  if (error || !data) return null

  const shown = data.changes.slice(0, MAX_CHANGES_SHOWN)
  return (
    <section className="border-t border-border px-5 py-3">
      <h3 className="mb-1 text-[10px] font-semibold uppercase tracking-wider text-muted-foreground">
        Change history
      </h3>
      <p className="py-1 text-xs text-muted-foreground">
        {data.seenInScans > 0
          ? `Seen in ${data.seenInScans} scan${data.seenInScans === 1 ? '' : 's'}${data.firstScanSeenAt ? ` since ${formatLocal(data.firstScanSeenAt)}` : ''}`
          : 'Scan history starts with the next scan'}
      </p>
      {shown.length === 0 ? (
        <p className="py-1 text-xs text-muted-foreground">No changes recorded yet.</p>
      ) : (
        <ol className="divide-y divide-border/60">
          {shown.map((change, index) => (
            <ChangeEntry
              key={change.id}
              change={change}
              previous={data.changes.slice(index + 1).find((c) => c.kind === change.kind)}
            />
          ))}
        </ol>
      )}
      {data.changes.length > MAX_CHANGES_SHOWN && (
        <p className="pt-1 text-[11px] text-muted-foreground">
          Showing the latest {MAX_CHANGES_SHOWN} of {data.changes.length} changes.
        </p>
      )}
    </section>
  )
}

function ChangeEntry({ change, previous }: { change: AssetChange; previous?: AssetChange }) {
  const fields = changedFields(change, previous)
  return (
    <li className="py-2 text-xs">
      <div className="mb-1 flex items-center justify-between gap-2">
        <span className="font-medium">{formatLocal(change.observedAt)}</span>
        <span className="text-[10px] uppercase tracking-wider text-muted-foreground">
          {previous ? 'Changed' : 'First recorded'}
        </span>
      </div>
      {previous ? (
        <ul className="space-y-0.5">
          {fields.map((f) => (
            <li key={f.field} className="break-words">
              <span className="text-muted-foreground">{fieldLabels[f.field] ?? f.field}: </span>
              <span className="line-through opacity-70">{showValue(f.field, f.from)}</span>
              {' → '}
              <span>{showValue(f.field, f.to)}</span>
            </li>
          ))}
        </ul>
      ) : (
        <p className="break-words text-muted-foreground">
          {fields
            .filter((f) => f.to !== null && f.to !== undefined && f.to !== false)
            .map((f) => `${fieldLabels[f.field] ?? f.field}: ${showValue(f.field, f.to)}`)
            .join(' · ')}
        </p>
      )}
    </li>
  )
}

function AssetFacts({ asset }: { asset: AssetEvidence }) {
  const http = [
    asset.httpStatus != null ? `HTTP ${asset.httpStatus}` : null,
    asset.httpsStatus != null ? `HTTPS ${asset.httpsStatus}` : null,
    asset.httpsRedirect === true
      ? 'redirects to HTTPS'
      : asset.httpsRedirect === false
        ? 'no HTTPS redirect'
        : null,
  ].filter(Boolean)

  return (
    <>
      <Fact label="Addresses" value={asset.addresses.join(', ')} mono />
      <Fact label="CNAME chain" value={asset.cnameChain.join(' → ')} mono />
      <Fact
        label="DNS notes"
        value={[
          asset.danglingCname ? 'CNAME target does not exist' : null,
          asset.isWildcard ? 'Wildcard DNS' : null,
          asset.hasNonPublicAddress ? 'Private address in public DNS' : null,
        ]
          .filter(Boolean)
          .join(' · ')}
      />
      <Fact label="Web" value={http.join(' · ') || asset.probeError?.replaceAll('_', ' ')} />
      <Fact label="Page title" value={asset.httpTitle} />
      <Fact label="Server" value={asset.httpServer} />
      <Fact label="Found via" value={asset.sources.join(', ')} />
      <Fact label="Last checked" value={formatLocal(asset.lastCheckedAt)} />
    </>
  )
}

function WhoisFacts({ whois }: { whois: WhoisEvidence }) {
  return (
    <>
      <Fact label="Registrar" value={whois.registrar} />
      <Fact label="Registered" value={formatLocal(whois.registeredAt)} />
      <Fact label="Expires" value={formatLocal(whois.expiresAt)} />
      <Fact label="Name servers" value={whois.nameServers.join(', ')} mono />
      <Fact label="Registry status" value={whois.statusCodes.join(', ')} mono />
      <Fact label="Transfer lock" value={whois.hasTransferLock ? 'Yes' : 'No'} />
      <Fact
        label="WHOIS privacy"
        value={
          whois.privacyEnabled == null ? 'Unknown' : whois.privacyEnabled ? 'Enabled' : 'Disabled'
        }
      />
      <Fact
        label="DNSSEC"
        value={
          whois.dnssecSigned == null ? 'Unknown' : whois.dnssecSigned ? 'Signed' : 'Not signed'
        }
      />
      {whois.registrarChangedAt && (
        <Fact
          label="Registrar change"
          value={`${formatLocal(whois.registrarChangedAt)} (was ${whois.previousRegistrar ?? 'unknown'})`}
        />
      )}
      {whois.nameServersChangedAt && (
        <Fact
          label="Name server change"
          value={`${formatLocal(whois.nameServersChangedAt)} (was ${whois.previousNameServers.join(', ') || 'unknown'})`}
        />
      )}
      <Fact label="Source" value={`${whois.source} · ${whois.server}`} mono />
      <Fact label="Fetched" value={formatLocal(whois.fetchedAt)} />
    </>
  )
}

function Fact({ label, value, mono }: { label: string; value?: string | null; mono?: boolean }) {
  if (!value) return null
  return (
    <div className="grid grid-cols-[9rem_minmax(0,1fr)] gap-3 py-2 text-xs">
      <dt className="text-[10px] font-semibold uppercase tracking-wider text-muted-foreground">
        {label}
      </dt>
      <dd className={mono ? 'break-all font-mono text-[11px]' : 'break-words'}>{value}</dd>
    </div>
  )
}
