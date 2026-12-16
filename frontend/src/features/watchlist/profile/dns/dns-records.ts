/** Rows and counts of the DNS Records tab (pure, unit-tested). */
import type { AssetProfile, DnsRecord } from '../api'

/** Record types in the order they are shown, matching what the scans collect. */
export const DNS_TYPES = ['A', 'AAAA', 'MX', 'CNAME', 'NS', 'TXT', 'CAA', 'SOA'] as const

export interface DnsRows {
  records: DnsRecord[]
  /** True when the full set from a scan is shown; false when only the basic records are known yet. */
  complete: boolean
  checkedAt: string | null
}

/**
 * The records to show: everything the last scan collected, or (until a scan has collected them) the basic records
 * already known from resolving the host and from WHOIS, without TTLs.
 */
export function dnsRows(profile: AssetProfile): DnsRows {
  if (profile.dnsRecords) {
    return {
      records: profile.dnsRecords.records,
      complete: true,
      checkedAt: profile.dnsRecords.checkedAt,
    }
  }

  const basic: [string, string[]][] = [
    ['A', profile.dns.a],
    ['AAAA', profile.dns.aaaa],
    ['CNAME', profile.dns.cname],
    ['NS', profile.dns.ns],
  ]
  return {
    records: basic.flatMap(([type, values]) =>
      values.map((value) => ({ type, name: '@', value, ttl: null })),
    ),
    complete: false,
    checkedAt: null,
  }
}

export interface DnsCounts {
  total: number
  ip: number
  mail: number
  nameServers: number
  byType: Record<string, number>
}

export function dnsCounts(records: DnsRecord[]): DnsCounts {
  const byType: Record<string, number> = {}
  for (const r of records) byType[r.type] = (byType[r.type] ?? 0) + 1
  return {
    total: records.length,
    ip: (byType.A ?? 0) + (byType.AAAA ?? 0),
    mail: byType.MX ?? 0,
    nameServers: byType.NS ?? 0,
    byType,
  }
}

/** One line of a record for copying: "www 3600 IN A 203.0.113.10", as in a zone file. */
export function recordLine(r: DnsRecord): string {
  return [r.name, r.ttl ?? '', 'IN', r.type, r.value].filter((p) => p !== '').join(' ')
}
