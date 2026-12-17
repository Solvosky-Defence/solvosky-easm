import { Crosshair, Minus, Pause, Play, Plus, RotateCcw } from 'lucide-react'
import { useMemo, useState } from 'react'
import type { ReactNode } from 'react'
import { ErrorState } from '../../components/feedback/States'
import { Skeleton } from '../../components/ui/Skeleton'
import { cn } from '../../lib/cn'
import { useWorkspaceModules } from '../workspace/api'
import { useThreatMap } from './api'
import type { ThreatMapPoint } from './api'
import { flag, legend, placeName, rankOf, severityColor, useWorld } from './map-shared'
import { orbitingModules } from './module-orbit'
import { ThreatGlobe } from './ThreatGlobe'
import type { GlobeMarker } from './ThreatGlobe'
import type { GlobeFocus } from './use-globe-motion'

const MIN_ZOOM = 1
const MAX_ZOOM = 2.5
const ZOOM_STEP = 1.25

/** Zoom used when a place is picked in the list. */
const CITY_ZOOM = 2.2

/**
 * Global Threat Map: a 3D globe of where the organisation's public IP addresses are hosted. It turns by itself and
 * follows the cursor when dragged; colour = worst open finding at a place, beam height and badge = number of assets.
 * Zoom with the buttons, pause the turning, or pick a place in the list to turn the globe to it. All values are plain text.
 */
export function ThreatMap() {
  const world = useWorld()
  const threat = useThreatMap()
  const catalog = useWorkspaceModules()
  const modules = useMemo(() => orbitingModules(catalog.data ?? []), [catalog.data])
  const [zoom, setZoom] = useState(1)
  const [autoRotate, setAutoRotate] = useState(true)
  const [active, setActive] = useState<number | null>(null)
  const [pinned, setPinned] = useState<number | null>(null)
  const [focus, setFocus] = useState<GlobeFocus | null>(null)

  const data = threat.data
  const markers = useMemo<GlobeMarker[]>(
    () =>
      (data?.points ?? []).map((point, index) => ({
        index,
        point,
        color: severityColor[point.maxSeverity ?? 'none'],
      })),
    [data],
  )
  const shown = pinned ?? active
  const topPlaces = useMemo(
    () =>
      [...markers]
        .sort(
          (a, b) =>
            rankOf(b.point.maxSeverity) - rankOf(a.point.maxSeverity) ||
            b.point.assets - a.point.assets,
        )
        .slice(0, 6),
    [markers],
  )

  /**
   * Opens a place: flies there (zooming out from the current city, across and in) and shows its details. Closing
   * (null) zooms back out to the whole globe, which then turns by itself again.
   */
  const select = (index: number | null) => {
    setPinned(index)
    const m = index === null ? undefined : markers.find((x) => x.index === index)
    if (!m) {
      setZoom(1)
      return
    }
    setFocus({ longitude: m.point.longitude, latitude: m.point.latitude, zoom: CITY_ZOOM })
    setZoom(CITY_ZOOM)
  }

  /** A place picked in the list. */
  const focusOn = (m: GlobeMarker) => select(m.index)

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
        <div className="flex items-center gap-1.5" role="group" aria-label="Globe controls">
          <MapButton
            label={autoRotate ? 'Stop turning' : 'Turn the globe'}
            onClick={() => setAutoRotate((a) => !a)}
          >
            {autoRotate ? (
              <Pause className="size-4" aria-hidden="true" />
            ) : (
              <Play className="size-4" aria-hidden="true" />
            )}
          </MapButton>
          <MapButton
            label="Zoom in"
            onClick={() => setZoom((z) => Math.min(MAX_ZOOM, z * ZOOM_STEP))}
            disabled={zoom >= MAX_ZOOM}
          >
            <Plus className="size-4" aria-hidden="true" />
          </MapButton>
          <MapButton
            label="Zoom out"
            onClick={() => setZoom((z) => Math.max(MIN_ZOOM, z / ZOOM_STEP))}
            disabled={zoom <= MIN_ZOOM}
          >
            <Minus className="size-4" aria-hidden="true" />
          </MapButton>
          <MapButton
            label="Reset view"
            onClick={() => {
              setZoom(1)
              setPinned(null)
              setAutoRotate(true)
            }}
            disabled={zoom === 1 && pinned == null && autoRotate}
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
          <div
            className="map-surface relative h-full min-h-[300px] overflow-hidden sm:min-h-[340px]"
            onMouseLeave={() => setActive(null)}
          >
            {!world.data || threat.isLoading ? (
              <div className="grid h-full place-items-center p-8">
                <Skeleton className="aspect-square h-full rounded-full" />
              </div>
            ) : (
              <div className="relative mx-auto aspect-[48/19] h-full max-w-full">
                <ThreatGlobe
                  world={world.data}
                  markers={markers}
                  modules={modules}
                  zoom={zoom}
                  autoRotate={autoRotate}
                  focus={focus}
                  shown={shown}
                  onHover={setActive}
                  onSelect={select}
                  renderCard={(spot) => (
                    <MarkerCard
                      left={spot.left}
                      top={spot.top}
                      color={spot.color}
                      point={spot.point}
                      pinned={pinned != null}
                      onClose={() => select(null)}
                    />
                  )}
                />
              </div>
            )}

            {data && world.data && data.points.length === 0 && (
              <div className="pointer-events-none absolute inset-0 grid place-items-center px-6 text-center">
                <p className="max-w-sm rounded-lg border border-border bg-card/90 px-4 py-3 text-xs text-muted-foreground shadow-sm backdrop-blur-sm">
                  {data.pendingAddresses > 0
                    ? `Locating ${data.pendingAddresses} IP address${data.pendingAddresses === 1 ? '' : 'es'} – markers appear within a few minutes.`
                    : 'Markers appear here after the first scan finds your public IP addresses.'}
                </p>
              </div>
            )}

            <ul className="absolute bottom-2 left-3 flex flex-wrap gap-x-3 gap-y-1 rounded-md border border-[color-mix(in_oklab,var(--map-glow)_35%,transparent)] bg-transparent px-2 py-1 text-[10px] text-muted-foreground">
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
            {data && (
              <GlobeStats
                markers={markers}
                countries={data.countries}
                ips={data.locatedAddresses}
              />
            )}
            <span className="pointer-events-none absolute right-3 top-3 inline-flex items-center gap-1.5 rounded-full border border-[color-mix(in_oklab,var(--map-glow)_35%,transparent)] bg-transparent px-2.5 py-1 text-[10.5px] font-medium text-muted-foreground">
              <span
                className={cn('size-1.5 rounded-full bg-emerald', autoRotate && 'animate-pulse')}
                aria-hidden="true"
              />
              {autoRotate ? 'Live · turning' : 'Live · paused'}
            </span>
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
                      onClick={() => focusOn(m)}
                      className={cn(
                        'flex w-full items-center gap-3 px-4 py-2.5 text-left transition-colors hover:bg-surface-2',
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

/** Key numbers over the top-left corner of the globe. */
function GlobeStats({
  markers,
  countries,
  ips,
}: {
  markers: GlobeMarker[]
  countries: number
  ips: number
}) {
  const critical = markers.filter((m) => m.point.maxSeverity === 'Critical').length
  const stats = [
    { label: 'Locations', value: markers.length },
    { label: 'Countries', value: countries },
    { label: 'Located IPs', value: ips },
    { label: 'Critical places', value: critical, alert: critical > 0 },
  ]
  return (
    <dl className="pointer-events-none absolute left-3 top-3 flex flex-wrap gap-1.5">
      {stats.map((s) => (
        <div
          key={s.label}
          className="rounded-lg border border-[color-mix(in_oklab,var(--map-glow)_35%,transparent)] bg-transparent px-2.5 py-1"
        >
          <dt className="text-[10px] text-muted-foreground">{s.label}</dt>
          <dd
            className={cn(
              'font-mono text-sm font-semibold tabular-nums',
              s.alert && 'text-critical',
            )}
          >
            {s.value}
          </dd>
        </div>
      ))}
    </dl>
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

/** Short details of a place: where, how many assets and IPs, the worst finding and its first hosts. */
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
  if (left < -5 || left > 105 || top < -5 || top > 105) return null
  const alignRight = left > 60
  const below = top < 45
  const hosts = p.hosts.slice(0, 2)
  const moreHosts = p.assets - hosts.length
  return (
    <div
      role="dialog"
      aria-label={`Details for ${placeName(p)}`}
      className={cn(
        'panel-in absolute z-20 w-60 rounded-xl border border-border bg-card/95 p-3 text-left text-xs shadow-2xl backdrop-blur-md',
        alignRight ? '-translate-x-[calc(100%+14px)]' : 'translate-x-3.5',
        below ? 'translate-y-3.5' : '-translate-y-[calc(100%+14px)]',
      )}
      style={{ left: `${left}%`, top: `${top}%`, borderTopColor: color, borderTopWidth: 3 }}
    >
      <div className="flex items-start justify-between gap-2">
        <p className="min-w-0 truncate text-[13px] font-bold">
          <span className="mr-1.5" aria-hidden="true">
            {flag(p.countryCode)}
          </span>
          {p.city ?? p.country ?? 'Unknown location'}
        </p>
        {pinned && (
          <button
            type="button"
            onClick={onClose}
            className="-mr-1 -mt-0.5 rounded px-1.5 text-base leading-none text-muted-foreground hover:text-foreground"
            aria-label="Close details"
          >
            ×
          </button>
        )}
      </div>
      <p className="mt-0.5 text-[11px] text-muted-foreground">
        {p.assets} asset{p.assets === 1 ? '' : 's'} · {p.addresses} IP{p.addresses === 1 ? '' : 's'}
        {p.country && p.city ? ` · ${p.country}` : ''}
      </p>
      <p className="mt-2 flex items-center gap-1.5 font-medium">
        <span
          className="size-2 shrink-0 rounded-full"
          style={{ background: color }}
          aria-hidden="true"
        />
        {p.openFindings > 0
          ? `${p.openFindings} open finding${p.openFindings === 1 ? '' : 's'} · worst ${p.maxSeverity}`
          : 'No open findings'}
      </p>
      {hosts.length > 0 && (
        <p
          className="mt-1.5 truncate font-mono text-[11px] text-muted-foreground"
          title={p.hosts.join(', ')}
        >
          {hosts.join(', ')}
          {moreHosts > 0 ? ` +${moreHosts}` : ''}
        </p>
      )}
    </div>
  )
}
