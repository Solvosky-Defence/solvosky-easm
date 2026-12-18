import { Layers } from 'lucide-react'
import { Badge, type BadgeTone } from '../../components/ui/Badge'
import { Skeleton } from '../../components/ui/Skeleton'
import { useFindingHistory } from './findings-api'

/** One technology of the host (evidence.technologies, or the evidence cards of rows scanned before it). */
export interface TechRow {
  name: string
  category: string
  version: string | null
  lifecycle: string
  evidence: string
}

const MAX_ROWS = 100

const text = (value: unknown) =>
  typeof value === 'string' && value.trim().length > 0 ? value.trim() : null

/** "Up to date", "Version hidden" … → the label shown in the Lifecycle column. */
export function lifecycleLabel(status: string): string {
  switch (status) {
    case 'Version hidden':
    case 'Detected':
      return 'Not verifiable'
    default:
      return status
  }
}

function lifecycleTone(status: string): BadgeTone {
  switch (status) {
    case 'End-of-life':
      return 'critical'
    case 'Outdated':
      return 'warning'
    case 'Up to date':
    case 'Supported':
      return 'success'
    default:
      return 'neutral'
  }
}

/** "Server header" → HTTP Header, "page HTML" → Page HTML, "implied by WordPress" → Implied by WordPress. */
export function evidenceLabel(foundIn: string): string {
  const f = foundIn.toLowerCase()
  if (f.endsWith(' header')) return 'HTTP Header'
  if (f === 'page html') return 'Page HTML'
  if (f === 'cookie name') return 'Cookie'
  if (f === 'dns cname') return 'DNS CNAME'
  return foundIn.charAt(0).toUpperCase() + foundIn.slice(1)
}

/** Reads the technologies; anything missing or of the wrong type is dropped (all values shown as plain text). */
export function readTechRows(evidence: Record<string, unknown> | null | undefined): TechRow[] {
  const list = evidence?.technologies
  if (Array.isArray(list)) {
    return list
      .filter((t): t is Record<string, unknown> => !!t && typeof t === 'object')
      .map((t) => ({
        name: text(t.name),
        category: text(t.category) ?? 'Other',
        version: text(t.version),
        lifecycle: text(t.lifecycle) ?? 'Detected',
        evidence: text(t.evidence) ?? '—',
      }))
      .filter((t): t is TechRow => t.name !== null)
      .slice(0, MAX_ROWS)
  }

  // Rows scanned before the list existed: one card per technology after the "Web response" card.
  const checks = evidence?.checks
  if (!Array.isArray(checks)) return []
  return checks
    .filter((c): c is Record<string, unknown> => !!c && typeof c === 'object')
    .filter((c) => text(c.name) !== null && text(c.name) !== 'Web response')
    .map((c) => {
      const lines = Array.isArray(c.lines)
        ? c.lines.filter((l): l is string => typeof l === 'string')
        : []
      const line = (prefix: string) =>
        lines
          .find((l) => l.startsWith(prefix))
          ?.slice(prefix.length)
          .trim() || null
      const label = text(c.name) as string
      const match = /^(.+?) (\d[\w.+-]*)$/.exec(label)
      return {
        name: match ? match[1] : label,
        category: line('Category:') ?? 'Other',
        version: match ? match[2] : null,
        lifecycle: text(c.status) ?? 'Detected',
        evidence: line('Found in:') ?? '—',
      }
    })
    .slice(0, MAX_ROWS)
}

/** Tech Fingerprint: expanded row with every technology of the host, one per line. */
export function TechStackDetails({ findingId }: { findingId: string }) {
  const { data, isLoading, error } = useFindingHistory(findingId)
  const rows = readTechRows(data?.evidence)

  return (
    <section
      aria-label="Technology breakdown"
      className="overflow-hidden rounded-xl border border-primary/30 bg-card shadow-sm"
    >
      <header className="flex flex-wrap items-center gap-3 border-b border-primary/20 bg-primary/[0.06] px-4 py-3">
        <span className="grid size-8 shrink-0 place-items-center rounded-lg bg-primary/15 text-primary">
          <Layers className="size-4" aria-hidden="true" />
        </span>
        <div className="min-w-0">
          <h3 className="text-[13px] font-semibold text-foreground">Technology Breakdown</h3>
          <p className="text-[11px] text-muted-foreground">
            Every technology found on the site, its version and support status
          </p>
        </div>
        {rows.length > 0 && (
          <span className="ml-auto rounded-full border border-primary/30 bg-primary/10 px-2.5 py-0.5 text-[11px] font-semibold text-primary">
            {rows.length} technolog{rows.length === 1 ? 'y' : 'ies'}
          </span>
        )}
      </header>
      <div className="p-4">
        {isLoading ? (
          <Skeleton className="h-40 w-full" />
        ) : error ? (
          <p className="text-[13px] text-muted-foreground">
            The technology details could not be loaded.
          </p>
        ) : rows.length === 0 ? (
          <p className="text-[13px] text-muted-foreground">
            No technology identified – details appear after the next scan.
          </p>
        ) : (
          <div className="overflow-x-auto rounded-lg border border-border">
            <table className="w-full text-left text-[12px]">
              <thead className="bg-surface-2 text-[11px] text-muted-foreground">
                <tr>
                  <th className="px-3 py-2 font-medium">Technology</th>
                  <th className="px-3 py-2 font-medium">Category</th>
                  <th className="px-3 py-2 font-medium">Version</th>
                  <th className="px-3 py-2 font-medium">Lifecycle</th>
                  <th className="px-3 py-2 font-medium">Evidence</th>
                </tr>
              </thead>
              <tbody>
                {rows.map((t, i) => (
                  <tr key={`${t.name}-${i}`} className="border-t border-border">
                    <td className="px-3 py-2 font-semibold text-foreground">{t.name}</td>
                    <td className="px-3 py-2 text-foreground">{t.category}</td>
                    <td className="px-3 py-2 font-mono text-foreground">
                      {t.version ?? (
                        <span className="font-sans text-muted-foreground">Not disclosed</span>
                      )}
                    </td>
                    <td className="px-3 py-2">
                      <Badge tone={lifecycleTone(t.lifecycle)}>{lifecycleLabel(t.lifecycle)}</Badge>
                    </td>
                    <td className="px-3 py-2 text-muted-foreground">{evidenceLabel(t.evidence)}</td>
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
