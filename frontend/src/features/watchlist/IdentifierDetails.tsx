import { Info } from 'lucide-react'
import { useState } from 'react'
import type { ReactNode } from 'react'
import { cn } from '../../lib/cn'
import type { WatchListItem } from '../workspace/api'
import { AddressList } from './AddressList'
import { formatDateTime } from '../admin/format'
import { countText, formatDay, isAddressType, monitorStatus, notScannedReason } from './format'
import { SubdomainList } from './SubdomainList'

type Tab = 'subdomains' | 'addresses'

/** What was found under one identifier, opened inline under its row (read-only). */
export function IdentifierDetails({ item }: { item: WatchListItem }) {
  const addressOnly = isAddressType(item.type)
  const [tab, setTab] = useState<Tab>(addressOnly ? 'addresses' : 'subdomains')
  const reason = notScannedReason(item)

  const facts = (
    <dl className="mb-4 grid gap-3 text-[12.5px] sm:grid-cols-2 lg:grid-cols-5">
      <Fact label="Asset">
        <span className="break-all font-mono">{item.value}</span>
      </Fact>
      <Fact label="Type">{item.typeName}</Fact>
      <Fact label="Status">{monitorStatus(item.status)}</Fact>
      <Fact label="Added on">{formatDay(item.submittedAt)}</Fact>
      <Fact label="Last scanned">
        {item.lastScannedAt ? formatDateTime(item.lastScannedAt) : 'Not scanned yet'}
      </Fact>
    </dl>
  )

  if (reason) {
    return (
      <section aria-label={`Details of ${item.value}`}>
        {facts}
        <p className="flex gap-2 text-[12.5px] text-muted-foreground">
          <Info className="mt-0.5 size-4 shrink-0 text-primary" aria-hidden="true" />
          {reason}
        </p>
      </section>
    )
  }

  const tabs: { key: Tab; label: string }[] = addressOnly
    ? [{ key: 'addresses', label: 'IP address' }]
    : [
        { key: 'subdomains', label: `Subdomains (${countText(item.subdomains)})` },
        { key: 'addresses', label: `IP addresses (${countText(item.addresses)})` },
      ]

  return (
    <section aria-label={`Details of ${item.value}`}>
      {facts}
      <div role="tablist" aria-label="Found under this identifier" className="mb-3 flex gap-1.5">
        {tabs.map((t) => (
          <button
            key={t.key}
            type="button"
            role="tab"
            aria-selected={tab === t.key}
            onClick={() => setTab(t.key)}
            className={cn(
              'h-8 rounded-lg border px-3 text-[12px] font-semibold transition-colors',
              tab === t.key
                ? 'border-primary bg-primary/10 text-primary'
                : 'border-border bg-surface text-muted-foreground hover:text-foreground',
            )}
          >
            {t.label}
          </button>
        ))}
      </div>
      <div role="tabpanel">
        {tab === 'subdomains' ? (
          <SubdomainList identifierId={item.id} />
        ) : (
          <AddressList identifierId={item.id} />
        )}
      </div>
    </section>
  )
}

function Fact({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="min-w-0">
      <dt className="text-[10.5px] font-semibold uppercase tracking-wider text-muted-foreground">
        {label}
      </dt>
      <dd className="mt-0.5">{children}</dd>
    </div>
  )
}
