import { FactsSkeleton, Skeleton } from '../../components/ui/Skeleton'
import { formatIst } from '../../lib/datetime'
import { useFinding } from './findings-api'
import type { AssetEvidence, WhoisEvidence } from './findings-api'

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
        <Fact label="First seen" value={formatIst(data.row.firstSeenAt)} />
        <Fact label="Last seen" value={formatIst(data.row.lastSeenAt)} />
        {data.statusChangedAt && (
          <Fact
            label="Status set"
            value={`${formatIst(data.statusChangedAt)}${data.statusChangedByName ? ` by ${data.statusChangedByName}` : data.autoResolvedAt ? ' automatically' : ''}`}
          />
        )}
        {data.whois ? <WhoisFacts whois={data.whois} /> : <AssetFacts asset={data.asset} />}
      </dl>
    </section>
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
      <Fact label="Last checked" value={formatIst(asset.lastCheckedAt)} />
    </>
  )
}

function WhoisFacts({ whois }: { whois: WhoisEvidence }) {
  return (
    <>
      <Fact label="Registrar" value={whois.registrar} />
      <Fact label="Registered" value={formatIst(whois.registeredAt)} />
      <Fact label="Expires" value={formatIst(whois.expiresAt)} />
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
          value={`${formatIst(whois.registrarChangedAt)} (was ${whois.previousRegistrar ?? 'unknown'})`}
        />
      )}
      {whois.nameServersChangedAt && (
        <Fact
          label="Name server change"
          value={`${formatIst(whois.nameServersChangedAt)} (was ${whois.previousNameServers.join(', ') || 'unknown'})`}
        />
      )}
      <Fact label="Source" value={`${whois.source} · ${whois.server}`} mono />
      <Fact label="Fetched" value={formatIst(whois.fetchedAt)} />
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
