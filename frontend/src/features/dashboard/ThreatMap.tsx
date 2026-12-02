import { useQuery } from '@tanstack/react-query'
import { geoContains, geoGraticule10, geoNaturalEarth1, geoPath } from 'd3-geo'
import { Crosshair, Minus, Plus, RotateCcw } from 'lucide-react'
import { useCallback, useMemo, useRef, useState } from 'react'
import type { ReactNode, PointerEvent as ReactPointerEvent } from 'react'
import { feature, mesh } from 'topojson-client'
import type { GeometryCollection, Topology } from 'topojson-specification'
import worldUrl from 'world-atlas/countries-110m.json?url'
import { ErrorState } from '../../components/feedback/States'
import { Skeleton } from '../../components/ui/Skeleton'
import { cn } from '../../lib/cn'
import { useThreatMap } from './api'
import type { MapSeverity, ThreatMapPoint } from './api'

// ─── Geometry ────────────────────────────────────────────────────────────────────────────────────
// Natural Earth 1:110m country shapes (world-atlas, public domain), served from our own origin and cached.

type WorldTopology = Topology<{ countries: GeometryCollection<{ name: string }> }>

const WIDTH = 960
const MIN_ZOOM = 1
const MAX_ZOOM = 8

function useWorld() {
  return useQuery({
    queryKey: ['world-atlas', 'countries-110m'] as const,
    queryFn: async ({ signal }) =>
      (await (await fetch(worldUrl, { signal })).json()) as WorldTopology,
    staleTime: Infinity,
    gcTime: Infinity,
  })
}

function buildMap(world: WorldTopology) {
  const all = feature(world, world.objects.countries)
  const countries = all.features.filter((f) => f.properties?.name !== 'Antarctica')
  const land = { type: 'FeatureCollection' as const, features: countries }
  const projection = geoNaturalEarth1().fitWidth(WIDTH - 20, land)
  const [[, top], [, bottom]] = geoPath(projection).bounds(land)
  projection.translate([projection.translate()[0] + 10, projection.translate()[1] - top + 10])
  const height = Math.ceil(bottom - top + 20)
  const path = geoPath(projection)
  return {
    height,
    projection,
    countries: countries.map((f) => ({
      id: String(f.id ?? f.properties?.name),
      name: f.properties?.name ?? '',
      feature: f,
      d: path(f) ?? '',
    })),
    borders: path(mesh(world, world.objects.countries, (a, b) => a !== b)) ?? '',
    graticule: path(geoGraticule10()) ?? '',
  }
}

// ─── Styling ─────────────────────────────────────────────────────────────────────────────────────

const severityColor: Record<MapSeverity | 'none', string> = {
  Critical: '#f43f5e',
  High: '#f97316',
  Medium: '#f59e0b',
  Low: '#38bdf8',
  Info: '#22d3ee',
  none: '#2dd4bf',
}

const severityRank: Record<MapSeverity, number> = {
  Info: 0,
  Low: 1,
  Medium: 2,
  High: 3,
  Critical: 4,
}

const legend: { label: string; key: MapSeverity | 'none' }[] = [
  { label: 'Critical', key: 'Critical' },
  { label: 'High', key: 'High' },
  { label: 'Medium', key: 'Medium' },
  { label: 'Low', key: 'Low' },
  { label: 'No open issues', key: 'none' },
]

function placeName(p: ThreatMapPoint) {
  return [p.city, p.region, p.country].filter(Boolean).join(', ') || 'Unknown location'
}

/** Country flag from an ISO 3166 alpha-2 code (regional indicator letters); empty when unknown. */
function flag(code?: string | null) {
  if (!code || !/^[A-Za-z]{2}$/.test(code)) return ''
  return String.fromCodePoint(...[...code.toUpperCase()].map((c) => 0x1f1e6 + c.charCodeAt(0) - 65))
}

type View = { k: number; x: number; y: number }
const HOME: View = { k: 1, x: 0, y: 0 }

/** Keeps the zoomed map covering the frame (no empty space beside it). */
function clampView(view: View, height: number): View {
  const k = Math.min(MAX_ZOOM, Math.max(MIN_ZOOM, view.k))
  return {
    k,
    x: Math.min(0, Math.max(WIDTH - WIDTH * k, view.x)),
    y: Math.min(0, Math.max(height - height * k, view.y)),
  }
}

// ─── Component ───────────────────────────────────────────────────────────────────────────────────

/**
 * Global Threat Map: real country shapes (Natural Earth projection) with a pulsing marker wherever the
 * organisation's public IP addresses are hosted. Colour = worst open finding there, badge = number of assets.
 * Zoom with the buttons, double-click or Ctrl + wheel; drag to pan; hover, focus or click a marker for details.
 * Countries that host assets are highlighted. All values are plain text.
 */
export function ThreatMap() {
  const world = useWorld()
  const threat = useThreatMap()
  const [view, setView] = useState<View>(HOME)
  const [active, setActive] = useState<number | null>(null)
  const [pinned, setPinned] = useState<number | null>(null)
  const svgRef = useRef<SVGSVGElement>(null)
  const drag = useRef<{ id: number; x: number; y: number; view: View; moved: boolean } | null>(null)

  const map = useMemo(() => (world.data ? buildMap(world.data) : null), [world.data])
  const height = map?.height ?? 480
  const points = useMemo(() => threat.data?.points ?? [], [threat.data])

  const markers = useMemo(() => {
    if (!map) return []
    return points.flatMap((p, index) => {
      const xy = map.projection([p.longitude, p.latitude])
      if (!xy) return []
      return [
        {
          x: xy[0],
          y: xy[1],
          point: p,
          index,
          color: severityColor[p.maxSeverity ?? 'none'],
          radius: 3.2 + Math.min(3, Math.log2(p.assets + 1) * 0.9),
        },
      ]
    })
  }, [map, points])

  /** Worst severity per highlighted country (countries that host at least one marker). */
  const hosting = useMemo(() => {
    const result = new Map<string, MapSeverity | 'none'>()
    if (!map) return result
    for (const c of map.countries) {
      for (const m of markers) {
        if (!geoContains(c.feature, [m.point.longitude, m.point.latitude])) continue
        const current = result.get(c.id)
        const next = m.point.maxSeverity ?? 'none'
        const rank = (s: MapSeverity | 'none' | undefined) =>
          s && s !== 'none' ? severityRank[s] : -1
        if (current === undefined || rank(next) > rank(current)) result.set(c.id, next)
      }
    }
    return result
  }, [map, markers])

  const zoomBy = useCallback(
    (factor: number, cx = WIDTH / 2, cy = height / 2) =>
      setView((v) => {
        const k = Math.min(MAX_ZOOM, Math.max(MIN_ZOOM, v.k * factor))
        return clampView(
          { k, x: cx - ((cx - v.x) * k) / v.k, y: cy - ((cy - v.y) * k) / v.k },
          height,
        )
      }),
    [height],
  )

  const focusOn = (index: number) => {
    const m = markers.find((x) => x.index === index)
    if (!m) return
    const k = Math.max(view.k, 3.5)
    setView(clampView({ k, x: WIDTH / 2 - m.x * k, y: height / 2 - m.y * k }, height))
    setPinned(index)
  }

  /** Pointer position in map units (viewBox), independent of the rendered size. */
  const toMap = (clientX: number, clientY: number) => {
    const rect = svgRef.current?.getBoundingClientRect()
    if (!rect || rect.width === 0) return { x: 0, y: 0, scale: 1 }
    const scale = WIDTH / rect.width
    return { x: (clientX - rect.left) * scale, y: (clientY - rect.top) * scale, scale }
  }

  const onPointerDown = (e: ReactPointerEvent<SVGSVGElement>) => {
    if (e.button !== 0) return
    drag.current = { id: e.pointerId, x: e.clientX, y: e.clientY, view, moved: false }
  }
  const onPointerMove = (e: ReactPointerEvent<SVGSVGElement>) => {
    const d = drag.current
    if (!d || d.id !== e.pointerId) return
    const { scale } = toMap(e.clientX, e.clientY)
    const dx = (e.clientX - d.x) * scale
    const dy = (e.clientY - d.y) * scale
    if (!d.moved && Math.hypot(dx, dy) < 3) return
    if (!d.moved) e.currentTarget.setPointerCapture(e.pointerId)
    d.moved = true
    setView(clampView({ ...d.view, x: d.view.x + dx, y: d.view.y + dy }, height))
  }
  const onPointerUp = (e: ReactPointerEvent<SVGSVGElement>) => {
    const d = drag.current
    drag.current = null
    if (d && !d.moved && e.target === e.currentTarget) setPinned(null) // click on empty map closes details
  }

  const shown = pinned ?? active
  const current = shown != null ? markers.find((m) => m.index === shown) : undefined
  const data = threat.data
  const topPlaces = useMemo(
    () =>
      [...markers]
        .sort(
          (a, b) =>
            (b.point.maxSeverity ? severityRank[b.point.maxSeverity] : -1) -
              (a.point.maxSeverity ? severityRank[a.point.maxSeverity] : -1) ||
            b.point.assets - a.point.assets,
        )
        .slice(0, 6),
    [markers],
  )

  return (
    <section className="threat-map panel overflow-hidden" aria-labelledby="threat-map-title">
      <header className="flex flex-wrap items-start justify-between gap-3 border-b border-border px-5 py-4">
        <div>
          <h2 id="threat-map-title" className="text-[15px] font-bold">
            Global Threat Map
          </h2>
          <p className="text-xs text-muted-foreground">
            {data
              ? `Hosting locations of ${data.locatedAddresses} monitored IP${data.locatedAddresses === 1 ? '' : 's'} across ${data.countries} countr${data.countries === 1 ? 'y' : 'ies'}${data.pendingAddresses > 0 ? ` · ${data.pendingAddresses} being located` : ''}`
              : 'Where your exposed IP addresses are hosted'}
          </p>
        </div>
        <div className="flex items-center gap-1.5" role="group" aria-label="Map zoom">
          <MapButton label="Zoom in" onClick={() => zoomBy(1.6)} disabled={view.k >= MAX_ZOOM}>
            <Plus className="size-4" aria-hidden="true" />
          </MapButton>
          <MapButton label="Zoom out" onClick={() => zoomBy(1 / 1.6)} disabled={view.k <= MIN_ZOOM}>
            <Minus className="size-4" aria-hidden="true" />
          </MapButton>
          <MapButton
            label="Reset view"
            onClick={() => {
              setView(HOME)
              setPinned(null)
            }}
            disabled={view.k === 1 && pinned == null}
          >
            <RotateCcw className="size-4" aria-hidden="true" />
          </MapButton>
        </div>
      </header>

      {threat.error || world.error ? (
        <ErrorState
          error={threat.error ?? world.error}
          onRetry={() => {
            void threat.refetch()
            void world.refetch()
          }}
        />
      ) : (
        <div className="grid xl:grid-cols-[minmax(0,1fr)_260px]">
          <div className="map-surface relative" onMouseLeave={() => setActive(null)}>
            {!map || threat.isLoading ? (
              <div className="aspect-[2/1] p-6">
                <Skeleton className="h-full w-full rounded-lg" />
              </div>
            ) : (
              <svg
                ref={svgRef}
                viewBox={`0 0 ${WIDTH} ${height}`}
                className="block w-full cursor-grab touch-none select-none active:cursor-grabbing"
                role="img"
                aria-label={`World map with ${markers.length} hosting locations`}
                onPointerDown={onPointerDown}
                onPointerMove={onPointerMove}
                onPointerUp={onPointerUp}
                onPointerCancel={() => (drag.current = null)}
                onDoubleClick={(e) => {
                  const p = toMap(e.clientX, e.clientY)
                  zoomBy(e.shiftKey ? 1 / 2 : 2, p.x, p.y)
                }}
                onWheel={(e) => {
                  if (!e.ctrlKey && !e.metaKey) return // plain wheel scrolls the page
                  const p = toMap(e.clientX, e.clientY)
                  zoomBy(e.deltaY < 0 ? 1.25 : 0.8, p.x, p.y)
                }}
              >
                <defs>
                  <radialGradient id="tm-glow">
                    <stop offset="0%" stopColor="currentColor" stopOpacity="0.55" />
                    <stop offset="100%" stopColor="currentColor" stopOpacity="0" />
                  </radialGradient>
                </defs>
                <g transform={`translate(${view.x} ${view.y}) scale(${view.k})`}>
                  <path
                    d={map.graticule}
                    className="map-graticule"
                    fill="none"
                    strokeWidth={0.6 / view.k}
                  />
                  {map.countries.map((c) => {
                    const sev = hosting.get(c.id)
                    return (
                      <path
                        key={c.id}
                        d={c.d}
                        className={sev ? 'map-country map-country-hosting' : 'map-country'}
                        style={sev ? { ['--host' as string]: severityColor[sev] } : undefined}
                      >
                        <title>{c.name}</title>
                      </path>
                    )
                  })}
                  <path
                    d={map.borders}
                    className="map-borders"
                    fill="none"
                    strokeWidth={0.5 / view.k}
                  />

                  {markers.map((m) => {
                    const r = m.radius / Math.sqrt(view.k)
                    return (
                      <g
                        key={m.index}
                        role="button"
                        tabIndex={0}
                        aria-label={`${placeName(m.point)}: ${m.point.assets} assets, ${m.point.openFindings} open findings`}
                        className="cursor-pointer outline-none"
                        style={{ color: m.color }}
                        onPointerDown={(e) => e.stopPropagation()}
                        onMouseEnter={() => setActive(m.index)}
                        onFocus={() => setActive(m.index)}
                        onBlur={() => setActive(null)}
                        onClick={() => setPinned((p) => (p === m.index ? null : m.index))}
                        onKeyDown={(e) => {
                          if (e.key === 'Enter' || e.key === ' ') {
                            e.preventDefault()
                            setPinned((p) => (p === m.index ? null : m.index))
                          }
                          if (e.key === 'Escape') setPinned(null)
                        }}
                      >
                        <circle cx={m.x} cy={m.y} r={r * 4} fill="url(#tm-glow)" />
                        <circle
                          cx={m.x}
                          cy={m.y}
                          r={r * 1.5}
                          fill="none"
                          stroke="currentColor"
                          strokeWidth={r * 0.35}
                          className="threat-pulse"
                          style={{ animationDelay: `${(m.index % 8) * 0.28}s` }}
                        />
                        <circle
                          cx={m.x}
                          cy={m.y}
                          r={r}
                          fill="currentColor"
                          stroke="var(--map-ocean)"
                          strokeWidth={r * 0.35}
                          className={cn('threat-core', shown === m.index && 'threat-core-active')}
                        />
                        {m.point.assets > 1 && (
                          <text
                            x={m.x}
                            y={m.y - r * 1.9}
                            textAnchor="middle"
                            className="map-badge"
                            fontSize={Math.max(7, 10 / Math.sqrt(view.k))}
                          >
                            {m.point.assets}
                          </text>
                        )}
                        <circle cx={m.x} cy={m.y} r={Math.max(9, r * 2.5)} fill="transparent" />
                      </g>
                    )
                  })}
                </g>
              </svg>
            )}

            {current && (
              <MarkerCard
                left={((view.x + current.x * view.k) / WIDTH) * 100}
                top={((view.y + current.y * view.k) / height) * 100}
                color={current.color}
                point={current.point}
                pinned={pinned != null}
                onClose={() => setPinned(null)}
              />
            )}

            {data && map && data.points.length === 0 && (
              <div className="pointer-events-none absolute inset-0 grid place-items-center px-6 text-center">
                <p className="max-w-sm rounded-lg border border-border bg-card/90 px-4 py-3 text-xs text-muted-foreground shadow-sm backdrop-blur-sm">
                  {data.pendingAddresses > 0
                    ? `Locating ${data.pendingAddresses} IP address${data.pendingAddresses === 1 ? '' : 'es'} – markers appear within a few minutes.`
                    : 'Markers appear here after the first scan finds your public IP addresses.'}
                </p>
              </div>
            )}

            <ul className="absolute bottom-2 left-3 flex flex-wrap gap-x-3 gap-y-1 rounded-md bg-card/80 px-2 py-1 text-[10px] text-muted-foreground backdrop-blur-sm">
              {legend.map((l) => (
                <li key={l.key} className="flex items-center gap-1.5">
                  <span
                    className="size-2 rounded-full"
                    style={{ background: severityColor[l.key] }}
                    aria-hidden="true"
                  />
                  {l.label}
                </li>
              ))}
            </ul>
          </div>

          <aside
            className="border-t border-border xl:border-l xl:border-t-0"
            aria-label="Top hosting locations"
          >
            <h3 className="px-4 pb-2 pt-4 text-[10px] font-semibold uppercase tracking-[0.14em] text-muted-foreground">
              Top locations
            </h3>
            {threat.isLoading ? (
              <div className="space-y-2 px-4 pb-4">
                {[0, 1, 2, 3].map((i) => (
                  <Skeleton key={i} className="h-10 w-full" />
                ))}
              </div>
            ) : topPlaces.length === 0 ? (
              <p className="px-4 pb-4 text-xs text-muted-foreground">No located assets yet.</p>
            ) : (
              <ol className="divide-y divide-border/60">
                {topPlaces.map((m) => (
                  <li key={m.index}>
                    <button
                      type="button"
                      onClick={() => focusOn(m.index)}
                      className={cn(
                        'flex w-full items-center gap-3 px-4 py-2.5 text-left hover:bg-surface-2',
                        shown === m.index && 'bg-surface-2',
                      )}
                    >
                      <span className="text-lg leading-none" aria-hidden="true">
                        {flag(m.point.countryCode) || '🌐'}
                      </span>
                      <span className="min-w-0 flex-1">
                        <span className="block truncate text-[13px] font-semibold">
                          {m.point.city ?? m.point.country ?? 'Unknown'}
                        </span>
                        <span className="block truncate text-[11px] text-muted-foreground">
                          {m.point.assets} asset{m.point.assets === 1 ? '' : 's'} ·{' '}
                          {m.point.country ?? '—'}
                        </span>
                      </span>
                      <span
                        className="size-2.5 shrink-0 rounded-full"
                        style={{ background: m.color, boxShadow: `0 0 8px ${m.color}` }}
                        title={m.point.maxSeverity ?? 'No open findings'}
                        aria-hidden="true"
                      />
                      <Crosshair
                        className="size-3.5 shrink-0 text-muted-foreground"
                        aria-hidden="true"
                      />
                    </button>
                  </li>
                ))}
              </ol>
            )}
          </aside>
        </div>
      )}
    </section>
  )
}

function MapButton({
  label,
  onClick,
  disabled,
  children,
}: {
  label: string
  onClick: () => void
  disabled?: boolean
  children: ReactNode
}) {
  return (
    <button
      type="button"
      onClick={onClick}
      disabled={disabled}
      aria-label={label}
      title={label}
      className="grid size-8 place-items-center rounded-lg border border-border bg-surface-2 text-foreground transition-colors hover:border-primary/50 hover:text-primary disabled:cursor-not-allowed disabled:opacity-40"
    >
      {children}
    </button>
  )
}

function MarkerCard({
  left,
  top,
  color,
  point: p,
  pinned,
  onClose,
}: {
  left: number
  top: number
  color: string
  point: ThreatMapPoint
  pinned: boolean
  onClose: () => void
}) {
  if (left < -5 || left > 105 || top < -5 || top > 105) return null // marker panned out of view
  const alignRight = left > 60
  const below = top < 40
  return (
    <div
      role="dialog"
      aria-label={`Details for ${placeName(p)}`}
      className={cn(
        'absolute z-20 w-72 rounded-xl border border-border bg-card/95 p-3.5 text-left text-xs shadow-2xl backdrop-blur-md',
        alignRight ? '-translate-x-[calc(100%+14px)]' : 'translate-x-3.5',
        below ? 'translate-y-3.5' : '-translate-y-[calc(100%+14px)]',
      )}
      style={{ left: `${left}%`, top: `${top}%`, borderTopColor: color, borderTopWidth: 3 }}
    >
      <div className="mb-2 flex items-start justify-between gap-2">
        <div className="min-w-0">
          <p className="truncate text-[13px] font-bold">
            <span className="mr-1.5" aria-hidden="true">
              {flag(p.countryCode)}
            </span>
            {placeName(p)}
          </p>
          <p className="text-[11px] text-muted-foreground">
            {p.assets} asset{p.assets === 1 ? '' : 's'} · {p.addresses} IP
            {p.addresses === 1 ? '' : 's'}
          </p>
        </div>
        {pinned && (
          <button
            type="button"
            onClick={onClose}
            className="rounded px-1.5 text-base leading-none text-muted-foreground hover:text-foreground"
            aria-label="Close details"
          >
            ×
          </button>
        )}
      </div>
      <p className="mb-2.5 flex items-center gap-1.5 font-medium">
        <span className="size-2 rounded-full" style={{ background: color }} aria-hidden="true" />
        {p.openFindings > 0
          ? `${p.openFindings} open finding${p.openFindings === 1 ? '' : 's'} · worst ${p.maxSeverity}`
          : 'No open findings'}
      </p>
      <dl className="space-y-2">
        <Row label="Hosts" values={p.hosts} more={p.assets - p.hosts.length} />
        <Row label="IP addresses" values={p.ips} more={p.addresses - p.ips.length} />
        {p.networks.length > 0 && <Row label="Network" values={p.networks} />}
      </dl>
    </div>
  )
}

function Row({ label, values, more = 0 }: { label: string; values: string[]; more?: number }) {
  return (
    <div>
      <dt className="text-[9px] font-semibold uppercase tracking-wider text-muted-foreground">
        {label}
      </dt>
      <dd className="break-all font-mono text-[11px] leading-relaxed">
        {values.join(', ')}
        {more > 0 ? ` +${more} more` : ''}
      </dd>
    </div>
  )
}
