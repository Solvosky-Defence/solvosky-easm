import { MailCheck as MailIcon } from 'lucide-react'
import { cn } from '../../lib/cn'
import { Skeleton } from '../../components/ui/Skeleton'
import { CheckPill } from './cells'
import { type MailCheck, readChecks } from './EvidenceDetails'
import { useFindingHistory } from './findings-api'

/** Email Spoofing rows. */
export const AUTH_PROTOCOLS = ['SPF', 'DMARC', 'DKIM']

/** Mail Security rows. */
export const TRANSPORT_PROTOCOLS = ['MX', 'STARTTLS', 'MTA-STS', 'TLS-RPT']

/** DKIM keys from the card lines ("s1._domainkey → … · Key published · RSA 2048"). */
export interface DkimSummary {
  selectors: string[]
  algorithm: string | null
  keySize: string | null
}

export function readDkim(check: MailCheck): DkimSummary {
  const selectors: string[] = []
  const sizes = new Set<number>()
  for (const line of check.lines) {
    const selector = /^([^\s.]+)\._domainkey/.exec(line)
    if (selector) selectors.push(selector[1])
    const bits = / RSA (\d{3,5})\b/.exec(line)
    if (bits) sizes.add(Number(bits[1]))
  }
  const sorted = [...sizes].sort((a, b) => a - b)
  return {
    selectors: [...new Set(selectors)],
    algorithm: sorted.length > 0 ? 'RSA' : null,
    keySize: sorted.length > 0 ? sorted.map((b) => `${b}-bit`).join(', ') : null,
  }
}

/** The protocol rows in the given order (other cards are left out). */
export function protocolRows(
  checks: MailCheck[],
  protocols: string[] = AUTH_PROTOCOLS,
): MailCheck[] {
  return protocols
    .map((p) => checks.find((c) => c.name === p))
    .filter((c): c is MailCheck => c !== undefined)
}

function verdictTone(verdict: string): string {
  if (verdict === 'Spoofable') return 'bad'
  if (verdict === 'Spoof-protected') return 'good'
  if (verdict === 'Partial protection') return 'warn'
  if (verdict === 'TLS enforced') return 'good'
  if (verdict === 'Opportunistic TLS') return 'warn'
  if (verdict === 'No MX record') return 'bad'
  return 'neutral'
}

/** What each protocol does, shown under its name. */
const PROTOCOL_HINT: Record<string, string> = {
  SPF: 'Allowed senders',
  DMARC: 'Receiver policy',
  DKIM: 'Message signing',
  MX: 'Mail servers',
  STARTTLS: 'Encryption in transit',
  'MTA-STS': 'TLS enforcement',
  'TLS-RPT': 'TLS failure reports',
}

/** Left strip of a row in the result's colour. */
const accent: Record<string, string> = {
  good: 'before:bg-emerald',
  warn: 'before:bg-amber',
  bad: 'before:bg-critical',
  neutral: 'before:bg-border',
}

function CurrentRecord({ check }: { check: MailCheck }) {
  if (check.name === 'DKIM') {
    const dkim = readDkim(check)
    if (dkim.selectors.length === 0) {
      return <span className="italic text-muted-foreground">No key at the common selectors</span>
    }
    return (
      <dl className="grid grid-cols-[auto_1fr] gap-x-3 gap-y-1 text-[12px]">
        <dt className="font-semibold text-foreground">Selectors</dt>
        <dd className="flex flex-wrap gap-1">
          {dkim.selectors.map((s) => (
            <span
              key={s}
              className="rounded border border-border bg-surface-2 px-1.5 py-px font-mono text-[11px] text-foreground"
            >
              {s}
            </span>
          ))}
        </dd>
        {dkim.algorithm && (
          <>
            <dt className="font-semibold text-foreground">Algorithm</dt>
            <dd className="text-foreground">{dkim.algorithm}</dd>
          </>
        )}
        {dkim.keySize && (
          <>
            <dt className="font-semibold text-foreground">Key size</dt>
            <dd className="text-foreground">{dkim.keySize}</dd>
          </>
        )}
      </dl>
    )
  }
  if (check.name === 'MX') {
    const hosts = check.records
      .map((r) => /^(\d+)\s+(\S+?)\.?$/.exec(r.trim()))
      .filter((m): m is RegExpExecArray => m !== null)
    if (hosts.length === 0) {
      return (
        <span className="italic text-muted-foreground">{check.lines[0] ?? 'No MX record'}</span>
      )
    }
    return (
      <div className="space-y-1">
        <ul className="space-y-0.5 font-mono text-[11px] text-foreground">
          {hosts.map((m) => (
            <li key={m[0]} className="flex gap-3">
              <span className="w-6 text-right tabular-nums text-muted-foreground">{m[1]}</span>
              <span>{m[2]}</span>
            </li>
          ))}
        </ul>
        <p className="text-[11px] text-muted-foreground">
          {hosts.length} mail server{hosts.length === 1 ? '' : 's'} detected
        </p>
      </div>
    )
  }
  if (
    check.name === 'STARTTLS' ||
    (check.records.length === 0 && check.name !== 'SPF' && check.name !== 'DMARC')
  ) {
    // No record to show: what the check found, one line each.
    const lines = check.lines.filter((l) => !l.startsWith('Test: '))
    return lines.length === 0 ? (
      <span className="italic text-muted-foreground">Not published</span>
    ) : (
      <ul className="space-y-0.5 text-[12px] text-foreground">
        {lines.map((l) => (
          <li key={l} className="break-words">
            {l}
          </li>
        ))}
      </ul>
    )
  }
  if (check.records.length > 1) {
    return (
      <div className="space-y-1.5">
        {check.records.map((r) => (
          <code
            key={r}
            className="block whitespace-pre-wrap break-all rounded-md border border-border bg-surface-2 px-2.5 py-1.5 font-mono text-[11px] leading-relaxed text-foreground"
          >
            {r}
          </code>
        ))}
      </div>
    )
  }
  const record = check.records[0]
  return record ? (
    <code className="block whitespace-pre-wrap break-all rounded-md border border-border bg-surface-2 px-2.5 py-1.5 font-mono text-[11px] leading-relaxed text-foreground">
      {record}
    </code>
  ) : (
    <span className="italic text-muted-foreground">Not published</span>
  )
}

/**
 * Mail Defense expanded row: one table of protocols (result, current record / evidence, recommendation) –
 * SPF, DMARC and DKIM for Email Spoofing, MX, STARTTLS, MTA-STS and TLS-RPT for Mail Security.
 */
export function EmailAuthDetails({
  findingId,
  domain,
  verdict,
  protocols = AUTH_PROTOCOLS,
  title = 'Email Authentication Details',
}: {
  findingId: string
  domain: string
  verdict?: string
  protocols?: string[]
  title?: string
}) {
  const { data, isLoading, error } = useFindingHistory(findingId)
  const rows = protocolRows(readChecks(data?.evidence), protocols)
  const label =
    verdict ?? (typeof data?.evidence?.summary === 'string' ? data.evidence.summary : '')

  return (
    <section
      aria-label={title}
      className="overflow-hidden rounded-xl border border-primary/30 bg-card shadow-md"
    >
      <header className="flex flex-wrap items-center gap-3 border-b border-primary/20 bg-gradient-to-r from-primary/[0.08] to-transparent px-5 py-3.5">
        <span className="grid size-9 shrink-0 place-items-center rounded-lg bg-primary/15 text-primary ring-1 ring-primary/20">
          <MailIcon className="size-4" aria-hidden="true" />
        </span>
        <div className="min-w-0">
          <h3 className="text-[14px] font-bold tracking-tight text-foreground">{title}</h3>
          <p className="truncate font-mono text-[11px] text-muted-foreground">{domain}</p>
        </div>
        {label && (
          <span className="ml-auto">
            <CheckPill text={label} tone={verdictTone(label)} />
          </span>
        )}
      </header>
      <div className="p-4">
        {isLoading ? (
          <Skeleton className="h-40 w-full" />
        ) : error ? (
          <p className="text-[13px] text-muted-foreground">The DNS evidence could not be loaded.</p>
        ) : rows.length === 0 ? (
          <p className="text-[13px] text-muted-foreground">
            No evidence yet – it appears after the next scan.
          </p>
        ) : (
          <div className="overflow-x-auto rounded-lg border border-border shadow-sm">
            <table className="w-full border-collapse text-left text-[12px]">
              <thead>
                <tr className="border-b-2 border-border bg-surface-2">
                  {['Protocol', 'Result', 'Current record / evidence', 'Recommendation'].map(
                    (h, i) => (
                      <th
                        key={h}
                        scope="col"
                        className={cn(
                          'px-4 py-2.5 text-[11px] font-bold uppercase tracking-wider text-foreground',
                          i === 0 && 'w-32',
                          i === 1 && 'w-36',
                        )}
                      >
                        {h}
                      </th>
                    ),
                  )}
                </tr>
              </thead>
              <tbody>
                {rows.map((c) => (
                  <tr
                    key={c.name}
                    className="border-b border-border align-top transition-colors last:border-b-0 hover:bg-primary/[0.03]"
                  >
                    <td
                      className={cn(
                        'relative px-4 py-3 before:absolute before:inset-y-2 before:left-0 before:w-[3px] before:rounded-r',
                        accent[c.tone] ?? accent.neutral,
                      )}
                    >
                      <p className="text-[13px] font-bold text-foreground">{c.name}</p>
                      <p className="text-[10px] text-muted-foreground">{PROTOCOL_HINT[c.name]}</p>
                    </td>
                    <td className="px-4 py-3">
                      <CheckPill text={c.status} tone={c.tone} />
                    </td>
                    <td className="max-w-[30rem] px-4 py-3">
                      <CurrentRecord check={c} />
                    </td>
                    <td className="px-4 py-3 leading-relaxed text-foreground">
                      {c.recommendation || '—'}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>
    </section>
  )
}
