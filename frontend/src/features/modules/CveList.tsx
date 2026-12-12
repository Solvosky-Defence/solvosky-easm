import { ExternalLink } from 'lucide-react'

/** A CVE number as NVD writes it (CVE-2020-11022); anything else is never shown as a link. */
const CVE_ID = /^CVE-\d{4}-\d{4,7}$/

/** Keeps only well-formed CVE numbers, each once. */
export function cveIds(value: unknown, max = 20): string[] {
  if (!Array.isArray(value)) return []
  const ids = value.filter((v): v is string => typeof v === 'string' && CVE_ID.test(v))
  return [...new Set(ids)].slice(0, max)
}

/** CVE numbers stacked one per line, each opening its NVD page in a new tab. */
export function CveList({ ids }: { ids: string[] }) {
  if (ids.length === 0) return <span className="text-muted-foreground">—</span>
  return (
    <ul className="space-y-1">
      {ids.map((id) => (
        <li key={id}>
          <a
            href={`https://nvd.nist.gov/vuln/detail/${id}`}
            target="_blank"
            rel="noopener noreferrer nofollow"
            title={`Open ${id} on NVD in a new tab`}
            className="group inline-flex items-center gap-1 whitespace-nowrap rounded-md border border-border bg-surface-2 px-1.5 py-0.5 font-mono text-[11px] font-semibold text-info hover:border-primary/40 hover:underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/40"
          >
            {id}
            <ExternalLink
              className="size-3 opacity-60 group-hover:opacity-100"
              aria-hidden="true"
            />
          </a>
        </li>
      ))}
    </ul>
  )
}
