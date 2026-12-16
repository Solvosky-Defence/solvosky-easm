import { Download } from 'lucide-react'
import { useState } from 'react'
import type { RefObject } from 'react'
import { exportPdf, exportPng } from './export-map'

type Format = 'png' | 'pdf'

/** Downloads the map as shown (zoom and opened nodes included) as a PNG picture or a one-page PDF. */
export function SpiderExportButtons({
  svgRef,
  organization,
}: {
  svgRef: RefObject<SVGSVGElement | null>
  organization: string
}) {
  const [busy, setBusy] = useState<Format | null>(null)
  const [failed, setFailed] = useState(false)

  async function run(format: Format) {
    const svg = svgRef.current
    if (!svg || busy) return
    setBusy(format)
    setFailed(false)
    try {
      await (format === 'png' ? exportPng(svg, organization) : exportPdf(svg, organization))
    } catch (error) {
      // The reason goes to the browser console for support; the user sees a plain message.
      console.error('SpiderMap export failed', error)
      setFailed(true)
    } finally {
      setBusy(null)
    }
  }

  const button =
    'inline-flex h-9 items-center gap-1.5 rounded-lg border border-border bg-card px-3 text-[12.5px] font-medium transition-colors hover:bg-accent focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring disabled:opacity-60'

  return (
    <div className="flex items-center gap-2">
      {(['png', 'pdf'] as const).map((format) => (
        <button
          key={format}
          type="button"
          className={button}
          disabled={busy !== null}
          onClick={() => void run(format)}
        >
          <Download className="size-3.5" aria-hidden="true" />
          {busy === format ? 'Exporting…' : format.toUpperCase()}
        </button>
      ))}
      {failed && (
        <span role="alert" className="text-[12px] text-critical">
          The map could not be exported. Try again.
        </span>
      )}
    </div>
  )
}
