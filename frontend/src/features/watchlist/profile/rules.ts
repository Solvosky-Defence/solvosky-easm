import type { WatchListItem } from '../../workspace/api'
import { formatDay } from '../format'
import type { AssetHost, AssetProfile, ScanStatus } from './api'

export type Tone = 'good' | 'warn' | 'bad' | 'muted'

export interface Fact {
  label: string
  value: string
  tone?: Tone
}

const ok = (code: number | null | undefined) =>
  typeof code === 'number' && code >= 200 && code < 400

/** Resolving / Not resolving / Not checked yet, from the host's last DNS check. */
export function dnsStatus(host: AssetHost | null | undefined): Fact {
  if (!host) return { label: 'DNS status', value: 'Not checked yet', tone: 'muted' }
  return host.state === 'Inactive'
    ? { label: 'DNS status', value: 'Not resolving', tone: 'bad' }
    : { label: 'DNS status', value: 'Resolving', tone: 'good' }
}

/** Reachable when the website answered (2xx or 3xx) on HTTPS or HTTP in the last probe. */
export function websiteStatus(host: AssetHost | null | undefined): Fact {
  if (!host?.probedAt) return { label: 'Website status', value: 'Not checked yet', tone: 'muted' }
  return ok(host.httpsStatus) || ok(host.httpStatus)
    ? { label: 'Website status', value: 'Reachable', tone: 'good' }
    : { label: 'Website status', value: 'Not reachable', tone: 'bad' }
}

export function monitoringStatus(status: WatchListItem['status']): Fact {
  if (status === 'Verified') return { label: 'Monitoring status', value: 'Enabled', tone: 'good' }
  if (status === 'Pending')
    return { label: 'Monitoring status', value: 'Waiting for verification', tone: 'warn' }
  return { label: 'Monitoring status', value: 'Not monitored (rejected)', tone: 'bad' }
}

export function scanHealth(status: ScanStatus | null | undefined): Fact {
  switch (status) {
    case 'Succeeded':
      return { label: 'Scan health', value: 'Successful', tone: 'good' }
    case 'Partial':
      return { label: 'Scan health', value: 'Partly successful', tone: 'warn' }
    case 'Failed':
      return { label: 'Scan health', value: 'Failed', tone: 'bad' }
    default:
      return { label: 'Scan health', value: 'No scans yet', tone: 'muted' }
  }
}

/** Certificate line: "Valid until 14 Feb 2027 (DigiCert Inc)", "Expired on …", or not available. */
export function tlsStatus(host: AssetHost | null | undefined, now = Date.now()): Fact {
  const label = 'SSL/TLS certificate'
  if (!host?.tlsExpiresAt) return { label, value: 'Not available', tone: 'muted' }
  const expires = new Date(host.tlsExpiresAt).getTime()
  const issuer = host.tlsIssuer ? ` (${host.tlsIssuer})` : ''
  if (expires < now)
    return { label, value: `Expired on ${formatDay(host.tlsExpiresAt)}${issuer}`, tone: 'bad' }
  const days = Math.floor((expires - now) / 86_400_000)
  return {
    label,
    value: `Valid until ${formatDay(host.tlsExpiresAt)}${issuer}`,
    tone: days < 30 ? 'warn' : 'good',
  }
}

/** Web security rows of the host. */
export function webFacts(host: AssetHost | null | undefined): Fact[] {
  const code = (value: number | null | undefined) =>
    typeof value === 'number' ? `Answers (${value})` : 'No answer'
  return [
    tlsStatus(host),
    {
      label: 'HTTPS',
      value: host?.probedAt ? code(host.httpsStatus) : 'Not checked yet',
      tone: !host?.probedAt ? 'muted' : ok(host.httpsStatus) ? 'good' : 'bad',
    },
    {
      label: 'HTTP to HTTPS redirect',
      value: host?.httpsRedirect == null ? 'Not checked yet' : host.httpsRedirect ? 'Yes' : 'No',
      tone: host?.httpsRedirect == null ? 'muted' : host.httpsRedirect ? 'good' : 'warn',
    },
    { label: 'Web server', value: host?.server || '—' },
    { label: 'Page title', value: host?.title || '—' },
  ]
}

/** Asset Information panel. */
export function assetFacts(profile: AssetProfile): Fact[] {
  const { identifier, whois, host } = profile
  return [
    { label: 'Root domain', value: identifier.value },
    { label: 'Asset type', value: identifier.typeName },
    { label: 'Asset source', value: 'Added by SolvoSky support' },
    { label: 'Registrar', value: whois?.registrar || '—' },
    { label: 'Registered on', value: formatDay(whois?.registeredAt) },
    { label: 'Domain expires on', value: formatDay(whois?.expiresAt) },
    dnsStatus(host),
    websiteStatus(host),
  ]
}
