import { EmptyState } from '../../../components/feedback/States'
import type { AssetProfile } from './api'

const RECORDS = [
  { key: 'a', type: 'A' },
  { key: 'aaaa', type: 'AAAA' },
  { key: 'cname', type: 'CNAME' },
  { key: 'ns', type: 'NS' },
] as const

/** DNS records from the last proven resolution (A, AAAA, CNAME) and WHOIS (name servers). */
export function DnsTab({ profile }: { profile: AssetProfile }) {
  const rows = RECORDS.flatMap((r) => profile.dns[r.key].map((value) => ({ type: r.type, value })))

  return (
    <section className="panel p-4" aria-label="DNS Records">
      <h3 className="mb-2 text-[14px] font-semibold">DNS Records</h3>
      {rows.length === 0 ? (
        <EmptyState
          title="No DNS records yet"
          description="Records appear after the next scan resolves this asset."
        />
      ) : (
        <dl className="divide-y divide-border">
          {rows.map((r) => (
            <div
              key={`${r.type}-${r.value}`}
              className="flex items-center justify-between gap-4 py-2.5 text-[13px]"
            >
              <dt className="w-16 shrink-0 font-semibold">{r.type}</dt>
              <dd className="min-w-0 break-all text-right font-mono text-[12.5px] text-muted-foreground">
                {r.value}
              </dd>
            </div>
          ))}
        </dl>
      )}
    </section>
  )
}
