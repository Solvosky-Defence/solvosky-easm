import { Skeleton } from '../../components/ui/Skeleton'
import { CheckPill } from './cells'
import { useFindingHistory } from './findings-api'

/** One evidence card as stored by the scanners (Email Security, InfraSight). */
interface MailCheck {
  name: string
  status: string
  tone: string
  lines: string[]
  records: string[]
  recommendation: string
}

const MAX_CARDS = 8
const MAX_LINES = 30

/** Reads the cards from the finding evidence; anything unexpected is dropped (all values shown as plain text). */
export function readChecks(evidence: Record<string, unknown> | null | undefined): MailCheck[] {
  const raw = evidence?.checks
  if (!Array.isArray(raw)) return []
  const strings = (value: unknown) =>
    Array.isArray(value)
      ? value.filter((v): v is string => typeof v === 'string').slice(0, MAX_LINES)
      : []
  const text = (value: unknown) => (typeof value === 'string' ? value : '')
  return raw
    .filter((c): c is Record<string, unknown> => !!c && typeof c === 'object')
    .slice(0, MAX_CARDS)
    .map((c) => ({
      name: text(c.name),
      status: text(c.status),
      tone: text(c.tone),
      lines: strings(c.lines),
      records: strings(c.records),
      recommendation: text(c.recommendation),
    }))
    .filter((c) => c.name.length > 0)
}

/**
 * Expanded row of the evidence-based tables (Email Security, InfraSight): one card per check or technology with
 * the result, what was found, the current record / evidence and the recommendation – from the finding's last scan.
 */
export function EvidenceDetails({
  findingId,
  source = 'DNS evidence',
}: {
  findingId: string
  /** Shown after "Security findings", e.g. "DNS evidence" or "Scan evidence". */
  source?: string
}) {
  const { data, isLoading, error } = useFindingHistory(findingId)

  if (isLoading) {
    return (
      <div className="grid gap-3 md:grid-cols-3">
        {[0, 1, 2].map((i) => (
          <Skeleton key={i} className="h-40 w-full" />
        ))}
      </div>
    )
  }
  if (error) {
    return <p className="text-[12px] text-muted-foreground">The details could not be loaded.</p>
  }

  const checks = readChecks(data?.evidence)
  const rawSummary = data?.evidence?.summary
  const summary = typeof rawSummary === 'string' ? rawSummary : null
  if (checks.length === 0) {
    return (
      <p className="text-[12px] text-muted-foreground">
        No details yet – they appear after the next scan.
      </p>
    )
  }

  return (
    <section aria-label="Security findings">
      <header className="mb-3 flex flex-wrap items-baseline gap-x-3 gap-y-1">
        <h3 className="text-[12px] font-semibold uppercase tracking-wider text-foreground">
          Security findings
        </h3>
        <span className="text-[11px] text-muted-foreground">
          {source}
          {summary ? ` · ${summary}` : ''}
        </span>
      </header>
      <div className="grid gap-3 md:grid-cols-2 xl:grid-cols-3">
        {checks.map((check) => (
          <article
            key={check.name}
            className="flex min-w-0 flex-col gap-2.5 rounded-lg border border-border bg-surface p-3.5"
          >
            <div className="flex items-center justify-between gap-2">
              <h4 className="text-[13px] font-bold text-foreground">{check.name}</h4>
              <CheckPill text={check.status} tone={check.tone} />
            </div>
            {check.lines.length > 0 && (
              <ul className="space-y-1 text-[12px] leading-snug text-muted-foreground">
                {check.lines.map((line, i) => (
                  <li key={i} className="break-words">
                    {line}
                  </li>
                ))}
              </ul>
            )}
            {check.records.length > 0 && (
              <div>
                <p className="mb-1 text-[10px] font-semibold uppercase tracking-wider text-muted-foreground">
                  Evidence
                </p>
                <div className="space-y-1.5">
                  {check.records.map((record, i) => (
                    <pre
                      key={i}
                      className="max-h-40 overflow-auto whitespace-pre-wrap break-all rounded-md border border-border bg-surface-2 px-2.5 py-1.5 font-mono text-[11px] text-foreground"
                    >
                      {record}
                    </pre>
                  ))}
                </div>
              </div>
            )}
            {check.recommendation && (
              <div className="mt-auto rounded-md border border-primary/20 bg-primary/5 px-2.5 py-2">
                <p className="mb-0.5 text-[10px] font-semibold uppercase tracking-wider text-primary">
                  Recommendation
                </p>
                <p className="text-[12px] leading-snug text-foreground">{check.recommendation}</p>
              </div>
            )}
          </article>
        ))}
      </div>
    </section>
  )
}
