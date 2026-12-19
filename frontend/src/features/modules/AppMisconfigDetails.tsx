import { ExternalLink, SlidersHorizontal } from 'lucide-react'
import type { ReactNode } from 'react'
import { Skeleton } from '../../components/ui/Skeleton'
import { useFindingHistory } from './findings-api'

/** The row details of one App Misconfiguration finding, as stored by the scan. */
export interface MisconfigDetail {
  category: string
  url: string
  owasp: string
  current: string
  impact: string
  recommendation: string
  evidence: string[]
  reference: string
}

const MAX_EVIDENCE = 20

/** Reads the details from the finding evidence; anything unexpected is dropped (all values shown as plain text). */
export function readMisconfigDetail(
  evidence: Record<string, unknown> | null | undefined,
): MisconfigDetail | null {
  const raw = evidence?.detail
  if (!raw || typeof raw !== 'object') return null
  const d = raw as Record<string, unknown>
  const text = (value: unknown) => (typeof value === 'string' ? value : '')
  const detail: MisconfigDetail = {
    category: text(d.category),
    url: text(d.url),
    owasp: text(d.owasp),
    current: text(d.current),
    impact: text(d.impact),
    recommendation: text(d.recommendation),
    evidence: Array.isArray(d.evidence)
      ? d.evidence.filter((e): e is string => typeof e === 'string').slice(0, MAX_EVIDENCE)
      : [],
    reference: text(d.reference),
  }
  return detail.url || detail.current ? detail : null
}

/** Only http(s) addresses become links; anything else is shown as text. */
function safeLink(value: string): string | null {
  try {
    const url = new URL(value)
    return url.protocol === 'https:' || url.protocol === 'http:' ? url.toString() : null
  } catch {
    return null
  }
}

/** A readable name for the reference page (OWASP cheat sheet, testing guide or Top 10 page). */
function referenceName(url: string): string {
  if (url.includes('cheatsheetseries.owasp.org')) return 'OWASP Cheat Sheet'
  if (url.includes('web-security-testing-guide')) return 'OWASP Web Security Testing Guide'
  if (url.includes('top10.owasp.org')) return 'OWASP Top 10:2025'
  return 'Reference'
}

function Row({ label, children }: { label: string; children: ReactNode }) {
  return (
    <tr className="border-b border-border/60 last:border-b-0 transition-colors hover:bg-accent/40">
      <th
        scope="row"
        className="w-52 px-4 py-3 align-top text-[11px] font-bold uppercase tracking-wider text-muted-foreground"
      >
        {label}
      </th>
      <td className="px-4 py-3 align-top text-[12.5px] text-foreground">{children}</td>
    </tr>
  )
}

/**
 * App Misconfiguration expanded row: affected address, OWASP Top 10:2025 category, current configuration, risk,
 * recommendation, the evidence exactly as the scan saw it and a reference page.
 */
export function AppMisconfigDetails({ findingId, title }: { findingId: string; title: string }) {
  const { data, isLoading, error } = useFindingHistory(findingId)
  const detail = readMisconfigDetail(data?.evidence)
  const link = detail ? safeLink(detail.url) : null
  const reference = detail ? safeLink(detail.reference) : null

  return (
    <section
      aria-label="Misconfiguration details"
      className="overflow-hidden rounded-xl border border-primary/30 bg-card shadow-md"
    >
      <header className="flex flex-wrap items-center gap-3 border-b border-primary/20 bg-gradient-to-r from-primary/[0.08] to-transparent px-5 py-3.5">
        <span className="grid size-9 shrink-0 place-items-center rounded-lg bg-primary/15 text-primary ring-1 ring-primary/20">
          <SlidersHorizontal className="size-4" aria-hidden="true" />
        </span>
        <div className="min-w-0">
          <h3 className="text-[14px] font-bold tracking-tight text-foreground">{title}</h3>
          {detail?.category && (
            <p className="truncate text-[11px] text-muted-foreground">{detail.category}</p>
          )}
        </div>
      </header>
      <div className="p-4">
        {isLoading ? (
          <Skeleton className="h-48 w-full" />
        ) : error ? (
          <p className="text-[13px] text-muted-foreground">The details could not be loaded.</p>
        ) : !detail ? (
          <p className="text-[13px] text-muted-foreground">
            No details yet – they appear after the next scan.
          </p>
        ) : (
          <div className="overflow-x-auto rounded-lg border border-border shadow-sm">
            <table className="w-full border-collapse text-left">
              <tbody>
                <Row label="Affected URL">
                  {link ? (
                    <a
                      href={link}
                      target="_blank"
                      rel="noopener noreferrer nofollow"
                      className="break-all font-mono text-[12px] text-primary hover:underline"
                    >
                      {detail.url}
                    </a>
                  ) : (
                    <span className="break-all font-mono text-[12px]">{detail.url}</span>
                  )}
                </Row>
                <Row label="OWASP Classification">{detail.owasp || '—'}</Row>
                <Row label="Current Configuration">
                  <span className="font-medium">{detail.current || '—'}</span>
                </Row>
                <Row label="Risk & Impact">{detail.impact || '—'}</Row>
                <Row label="Recommendations">{detail.recommendation || '—'}</Row>
                <Row label="Evidence">
                  {detail.evidence.length > 0 ? (
                    <pre className="whitespace-pre-wrap break-all rounded-md border border-border bg-surface-2 px-3 py-2 font-mono text-[11.5px] leading-relaxed text-critical">
                      {detail.evidence.join('\n')}
                    </pre>
                  ) : (
                    '—'
                  )}
                </Row>
                <Row label="Reference">
                  {reference ? (
                    <a
                      href={reference}
                      target="_blank"
                      rel="noopener noreferrer"
                      className="inline-flex items-center gap-1 underline decoration-dotted underline-offset-4 hover:text-primary"
                    >
                      {referenceName(reference)}
                      <ExternalLink className="size-3.5" aria-hidden="true" />
                    </a>
                  ) : (
                    '—'
                  )}
                </Row>
              </tbody>
            </table>
          </div>
        )}
      </div>
    </section>
  )
}
