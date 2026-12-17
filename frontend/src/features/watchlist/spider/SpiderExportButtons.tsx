import { ChevronDown, Download, FileImage, FileText } from 'lucide-react'
import { useState } from 'react'
import type { RefObject } from 'react'
import { usePopover } from '../../../lib/use-popover'
import { exportPdf, exportPng } from './export-map'

type Format = 'png' | 'pdf'

const FORMATS: { format: Format; label: string; hint: string; Icon: typeof FileText }[] = [
  { format: 'png', label: 'PNG', hint: 'Picture of the map as shown', Icon: FileImage },
  { format: 'pdf', label: 'PDF', hint: 'One-page report to share or print', Icon: FileText },
]

/** One "Export" button with PNG and PDF inside: the map as shown (zoom and opened nodes included). */
export function SpiderExportButtons({
  svgRef,
  organization,
}: {
  svgRef: RefObject<SVGSVGElement | null>
  organization: string
}) {
  const { open, setOpen, ref } = usePopover()
  const [busy, setBusy] = useState<Format | null>(null)
  const [failed, setFailed] = useState(false)

  async function run(format: Format) {
    setOpen(false)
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

  return (
    <div ref={ref} className="relative">
      <button
        type="button"
        aria-haspopup="menu"
        aria-expanded={open}
        disabled={busy !== null}
        onClick={() => setOpen(!open)}
        className="inline-flex h-10 items-center gap-2 rounded-lg border border-border bg-surface px-3.5 text-[13px] font-semibold shadow-xs hover:border-primary/40 hover:text-primary focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring disabled:opacity-60"
      >
        <Download className="size-4" aria-hidden="true" />
        {busy ? `Exporting ${busy.toUpperCase()}…` : 'Export'}
        <ChevronDown className="size-3.5 text-muted-foreground" aria-hidden="true" />
      </button>
      {open && (
        <div
          role="menu"
          aria-label="Export format"
          className="absolute right-0 z-30 mt-1 w-64 rounded-xl border border-border bg-surface p-1 shadow-2xl"
        >
          {FORMATS.map(({ format, label, hint, Icon }) => (
            <button
              key={format}
              type="button"
              role="menuitem"
              onClick={() => void run(format)}
              className="flex w-full items-start gap-3 rounded-lg px-3 py-2 text-left hover:bg-accent focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
            >
              <Icon className="mt-0.5 size-4 shrink-0 text-primary" aria-hidden="true" />
              <span>
                <span className="block text-[13px] font-semibold">Export {label}</span>
                <span className="block text-[11.5px] text-muted-foreground">{hint}</span>
              </span>
            </button>
          ))}
        </div>
      )}
      {failed && (
        <p role="alert" className="absolute right-0 mt-1 w-64 text-right text-[12px] text-critical">
          The map could not be exported. Try again.
        </p>
      )}
    </div>
  )
}
