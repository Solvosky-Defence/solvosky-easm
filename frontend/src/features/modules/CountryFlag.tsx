import { useEffect, useState } from 'react'

type FlagSet = Record<string, string | undefined>

// The flag SVGs are bundled (no request to another site, allowed by the CSP's "img-src data:") and loaded once, on
// first use, as their own chunk. Emoji flags are not used: Windows shows them as two letters.
let flagSet: Promise<FlagSet> | undefined
function loadFlags(): Promise<FlagSet> {
  flagSet ??= import('country-flag-icons/string/3x2').then((m) => m as unknown as FlagSet)
  return flagSet
}

/** A country's flag from its ISO 3166 alpha-2 code; the country's name is the tooltip. "—" without a code. */
export function CountryFlag({ code, name }: { code: string; name?: string }) {
  const iso = /^[A-Za-z]{2}$/.test(code) ? code.toUpperCase() : ''
  const [svg, setSvg] = useState<string | null>(null)

  useEffect(() => {
    if (!iso) return
    let active = true
    void loadFlags().then((flags) => {
      if (active) setSvg(flags[iso] ?? null)
    })
    return () => {
      active = false
    }
  }, [iso])

  if (!iso) return <span>—</span>
  const label = name || iso
  // Same hover / keyboard-focus tooltip as the MX and Site symbols (shown at once, unlike a native title).
  return (
    <span
      className="group relative inline-flex rounded outline-none focus-visible:ring-2 focus-visible:ring-ring"
      tabIndex={0}
      role="img"
      aria-label={label}
    >
      {svg ? (
        <img
          src={`data:image/svg+xml;charset=utf-8,${encodeURIComponent(svg)}`}
          alt=""
          aria-hidden="true"
          className="inline-block h-4 w-6 rounded-[2px] object-cover shadow-[0_0_0_1px_var(--border)]"
        />
      ) : (
        <span className="font-mono text-[11px]" aria-hidden="true">
          {iso}
        </span>
      )}
      <span
        className="pointer-events-none absolute bottom-full left-1/2 z-20 mb-1.5 w-max max-w-xs -translate-x-1/2 rounded-md border border-border bg-popover px-2 py-1 text-[11px] font-semibold text-popover-foreground opacity-0 shadow-lg transition-opacity duration-150 group-hover:opacity-100 group-focus-visible:opacity-100"
        aria-hidden="true"
      >
        {label}
      </span>
    </span>
  )
}
