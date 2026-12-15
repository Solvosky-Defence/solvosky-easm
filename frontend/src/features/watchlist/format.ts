import type { BadgeTone } from '../../components/ui/Badge'
import type { WatchListItem } from '../workspace/api'
import type { AssetState } from './api'

/** Identifier types whose subdomains and IP addresses are found by the scans. */
export const NAME_TYPES = ['domain', 'subdomain'] as const
export const ADDRESS_TYPE = 'ip-address'

export const isNameType = (type: string) => (NAME_TYPES as readonly string[]).includes(type)
export const isAddressType = (type: string) => type === ADDRESS_TYPE

export const STATE_LABELS: Record<AssetState, string> = {
  New: 'New',
  Active: 'Active',
  Inactive: 'Inactive',
}

export const STATE_TONES: Record<AssetState, BadgeTone> = {
  New: 'info',
  Active: 'success',
  Inactive: 'neutral',
}

/** A count in Indian grouping, or a dash when the type has no such count. */
export function countText(value: number | null | undefined): string {
  return typeof value === 'number' ? value.toLocaleString('en-IN') : '—'
}

/** "Mumbai, India", "India" or a dash. */
export function locationText(city?: string | null, country?: string | null): string {
  const parts = [city, country].filter((p): p is string => Boolean(p?.trim()))
  return parts.length > 0 ? parts.join(', ') : '—'
}

/** "AS15169 · Google LLC", either part alone, or a dash. */
export function networkText(asn?: string | null, network?: string | null): string {
  const parts = [asn, network].filter((p): p is string => Boolean(p?.trim()))
  return parts.length > 0 ? parts.join(' · ') : '—'
}

/** "+3 more" when the API listed fewer host names than it counted. */
export function moreText(listed: number, total: number): string | undefined {
  return total > listed ? `+${(total - listed).toLocaleString('en-IN')} more` : undefined
}

/** Monitoring status in plain words: a verified identifier is being monitored. */
export function monitorStatus(status: WatchListItem['status']): string {
  if (status === 'Verified') return 'Active'
  if (status === 'Pending') return 'Pending'
  return 'Rejected'
}

/** When monitoring started: the verification time, else when it was added. */
export function monitorSince(
  item: Pick<WatchListItem, 'submittedAt' | 'reviewedAt' | 'status'>,
): string {
  return item.status === 'Verified' && item.reviewedAt ? item.reviewedAt : item.submittedAt
}

/** Why an identifier has nothing listed under it yet, or undefined when the lists apply. */
export function notScannedReason(item: Pick<WatchListItem, 'type' | 'status'>): string | undefined {
  if (item.status === 'Pending') {
    return 'This identifier is waiting for verification. Scans start as soon as it is verified.'
  }
  if (item.status === 'Rejected') {
    return 'This identifier was not approved, so it is not scanned. Contact SolvoSky support if this is wrong.'
  }
  if (!isNameType(item.type) && !isAddressType(item.type)) {
    return 'SolvoSky monitors this identifier in your modules. Subdomains and IP addresses are listed only for domains, subdomains and IP addresses.'
  }
  return undefined
}

const MONTHS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec']
const IST_OFFSET_MS = 330 * 60_000

/** "11 Jun 2025" in India time (same text in every browser), or a dash. */
export function formatDay(iso: string | null | undefined): string {
  if (!iso) return '—'
  const time = new Date(iso).getTime()
  if (Number.isNaN(time)) return '—'
  const ist = new Date(time + IST_OFFSET_MS)
  const day = String(ist.getUTCDate()).padStart(2, '0')
  return `${day} ${MONTHS[ist.getUTCMonth()]} ${ist.getUTCFullYear()}`
}
