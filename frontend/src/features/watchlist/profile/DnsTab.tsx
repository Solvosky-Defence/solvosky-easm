import { useState } from 'react'
import { EmptyState } from '../../../components/feedback/States'
import { formatIst } from '../../../lib/datetime'
import { cn } from '../../../lib/cn'
import type { AssetProfile } from './api'
import { CopyButton } from './dns/CopyButton'
import { DNS_TYPES, dnsCounts, dnsRows, recordLine } from './dns/dns-records'

/**
 * DNS Records of the asset: totals (all records, IP, mail, name servers), a filter per record type, and every record
 * with its host, value and TTL, each one copyable. Shows the full set the last scan collected, or the basic records
 * known so far until then.
 */
export function DnsTab({ profile }: { profile: AssetProfile }) {
  const [type, setType] = useState<string | null>(null)
  const { records, complete, checkedAt } = dnsRows(profile)
  const counts = dnsCounts(records)
  const shown = type ? records.filter((r) => r.type === type) : records

  const cards = [
    { label: 'Total Records', value: counts.total },
    { label: 'IP Records', value: counts.ip },
    { label: 'Mail Records', value: counts.mail },
    { label: 'Name Servers', value: counts.nameServers },
  ]

  const pill = (active: boolean) =>
    cn(
      'h-8 rounded-full border px-3.5 text-[12.5px] font-medium transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring',
      active
        ? 'border-foreground bg-foreground text-background'
        : 'border-border text-muted-foreground hover:bg-accent hover:text-foreground',
    )

  return (
    <section className="space-y-4" aria-label="DNS Records">
      <div className="grid grid-cols-2 gap-3 lg:grid-cols-4">
        {cards.map((card) => (
          <div key={card.label} className="panel p-4">
            <p className="text-[13px] text-muted-foreground">{card.label}</p>
            <p className="mt-1 font-display text-3xl font-bold tabular-nums">
              {card.value.toLocaleString('en-IN')}
            </p>
          </div>
        ))}
      </div>

      <div className="flex flex-wrap gap-2" role="group" aria-label="Record type">
        <button
          type="button"
          aria-pressed={type === null}
          className={pill(type === null)}
          onClick={() => setType(null)}
        >
          All Records
        </button>
        {DNS_TYPES.map((t) => (
          <button
            key={t}
            type="button"
            aria-pressed={type === t}
            className={pill(type === t)}
            onClick={() => setType(type === t ? null : t)}
          >
            {t}
            {counts.byType[t] ? (
              <span className="ml-1.5 tabular-nums opacity-70">{counts.byType[t]}</span>
            ) : null}
          </button>
        ))}
      </div>

      <div className="panel overflow-x-auto">
        {shown.length === 0 ? (
          <EmptyState
            title={type ? `No ${type} records` : 'No DNS records yet'}
            description={
              type
                ? 'This domain has no records of this type.'
                : 'Records appear after the next scan resolves this asset.'
            }
          />
        ) : (
          <table className="w-full min-w-[640px] text-[13px]">
            <thead>
              <tr className="border-b border-border text-left text-[12px] text-muted-foreground">
                <th className="px-4 py-2.5 font-medium">Type</th>
                <th className="px-4 py-2.5 font-medium">Host</th>
                <th className="px-4 py-2.5 font-medium">Value</th>
                <th className="px-4 py-2.5 font-medium">TTL</th>
                <th className="w-12 px-2 py-2.5">
                  <span className="sr-only">Copy</span>
                </th>
              </tr>
            </thead>
            <tbody>
              {shown.map((r) => (
                <tr
                  key={`${r.type}-${r.name}-${r.value}`}
                  className="border-b border-border last:border-b-0"
                >
                  <td className="px-4 py-2.5 font-semibold">{r.type}</td>
                  <td className="px-4 py-2.5 font-mono text-[12.5px]">{r.name}</td>
                  <td className="max-w-[420px] break-all px-4 py-2.5 font-mono text-[12.5px]">
                    {r.value}
                  </td>
                  <td className="px-4 py-2.5 tabular-nums text-muted-foreground">{r.ttl ?? '—'}</td>
                  <td className="px-2 py-1.5">
                    <CopyButton text={recordLine(r)} label={`Copy ${r.type} record ${r.value}`} />
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </div>

      <p className="text-[12px] text-muted-foreground">
        {complete && checkedAt
          ? `Records collected ${formatIst(checkedAt)}.`
          : 'Showing the records known so far. MX, TXT, CAA and SOA records and TTLs appear after the next scan.'}
      </p>
    </section>
  )
}
