import { geoContains, geoGraticule10, geoOrthographic, geoPath } from 'd3-geo'
import { memo, useMemo, useRef, useState } from 'react'
import type { PointerEvent as ReactPointerEvent, ReactNode } from 'react'
import { feature, mesh } from 'topojson-client'
import { cn } from '../../lib/cn'
import type { MapSeverity, ThreatMapPoint } from './api'
import { dragTo, isFacing, starField } from './globe'
import type { Rotation } from './globe'
import { GlobeMarkerDot } from './GlobeMarkerDot'
import type { PlacedMarker } from './GlobeMarkerDot'
import { rankOf, severityColor } from './map-shared'
import type { WorldTopology } from './map-shared'
import type { OrbitingModule } from './module-orbit'
import { ModuleGradients, ModuleOrbitLines, ModuleOrbits } from './ModuleOrbits'
import { useGlobeMotion } from './use-globe-motion'
import type { GlobeFocus } from './use-globe-motion'
import { prefersReducedMotion } from './use-count-up'

export const GLOBE_WIDTH = 960
export const GLOBE_HEIGHT = 380
const RADIUS = 148
const CX = GLOBE_WIDTH / 2
const CY = GLOBE_HEIGHT / 2

/** A place on the globe as the panel needs it: its index in the API list and its colour. */
export interface GlobeMarker {
  index: number
  point: ThreatMapPoint
  color: string
}

/** Where a marker is on screen, in percent of the globe's frame (for the details card). */
export interface MarkerSpot extends GlobeMarker {
  left: number
  top: number
}

function buildGeo(world: WorldTopology) {
  const countries = feature(world, world.objects.countries)
  return {
    land: countries,
    borders: mesh(world, world.objects.countries, (a, b) => a !== b),
    countries: countries.features.map((f, i) => ({ id: String(f.id ?? i), feature: f })),
    graticule: geoGraticule10(),
  }
}

/** Stars behind the globe: fixed, drawn once. */
const STARS = starField(140, GLOBE_WIDTH, GLOBE_HEIGHT)
const StarField = memo(function StarField() {
  return (
    <g className="globe-stars" aria-hidden="true">
      {STARS.map((star, i) => (
        <circle key={i} cx={star.x} cy={star.y} r={star.r} opacity={star.opacity} />
      ))}
    </g>
  )
})

/**
 * The organisation's hosting locations on a 3D globe (orthographic projection of real country shapes). It turns
 * slowly by itself and follows a drag; picking a place flies there (zooming out, across and in). Each place shows a
 * glowing beam coloured by its worst open finding, countries that host assets are tinted, and the security modules
 * circle it. Markers on the far side are hidden.
 */
export function ThreatGlobe({
  world,
  markers,
  modules,
  zoom,
  autoRotate,
  focus,
  shown,
  onHover,
  onSelect,
  renderCard,
}: {
  world: WorldTopology
  markers: GlobeMarker[]
  /** The organisation's modules circling the globe. */
  modules: OrbitingModule[]
  zoom: number
  autoRotate: boolean
  /** The place to fly to; a new object starts a new flight. */
  focus: GlobeFocus | null
  /** The marker whose details are shown. */
  shown: number | null
  onHover: (index: number | null) => void
  onSelect: (index: number | null) => void
  renderCard: (spot: MarkerSpot) => ReactNode
}) {
  const geo = useMemo(() => buildGeo(world), [world])
  const frame = useRef<SVGSVGElement>(null)
  const drag = useRef<{ id: number; x: number; y: number; start: Rotation; moved: boolean } | null>(
    null,
  )
  const [dragging, setDragging] = useState(false)
  const [burst, setBurst] = useState<{ index: number; key: number } | null>(null)
  const motion = useGlobeMotion({
    frame,
    zoom,
    focus,
    spinning: autoRotate && !dragging && shown === null && !prefersReducedMotion(),
  })
  const { rotation, zoom: scale } = motion.view

  const choose = (index: number | null) => {
    if (index !== null) setBurst({ index, key: Date.now() })
    onSelect(index)
  }

  const projection = useMemo(
    () =>
      geoOrthographic()
        .scale(RADIUS * scale)
        .translate([CX, CY])
        .rotate([rotation[0], rotation[1], 0])
        .clipAngle(90),
    [rotation, scale],
  )
  const path = geoPath(projection)

  /** Worst severity per country that hosts at least one place. */
  const hosting = useMemo(() => {
    const result = new Map<string, MapSeverity | 'none'>()
    for (const c of geo.countries) {
      for (const m of markers) {
        if (!geoContains(c.feature, [m.point.longitude, m.point.latitude])) continue
        const next = m.point.maxSeverity ?? 'none'
        const now = result.get(c.id)
        if (now === undefined || rankOf(next) > rankOf(now)) result.set(c.id, next)
      }
    }
    return result
  }, [geo, markers])
  const hostCountries = useMemo(
    () => geo.countries.filter((c) => hosting.has(c.id)),
    [geo, hosting],
  )

  const placed: PlacedMarker[] = markers.flatMap((m) => {
    if (!isFacing(rotation, m.point.longitude, m.point.latitude)) return []
    const base = projection([m.point.longitude, m.point.latitude])
    const lift = 1.05 + 0.035 * Math.log2(m.point.assets + 1)
    const tip = projection.scale(RADIUS * scale * lift)([m.point.longitude, m.point.latitude])
    projection.scale(RADIUS * scale)
    return base && tip ? [{ ...m, x: base[0], y: base[1], tipX: tip[0], tipY: tip[1] }] : []
  })
  const card = shown !== null ? placed.find((m) => m.index === shown) : undefined

  const onPointerDown = (e: ReactPointerEvent<SVGSVGElement>) => {
    if (e.button !== 0) return
    drag.current = {
      id: e.pointerId,
      x: e.clientX,
      y: e.clientY,
      start: motion.now().rotation,
      moved: false,
    }
  }
  const onPointerMove = (e: ReactPointerEvent<SVGSVGElement>) => {
    const d = drag.current
    if (!d || d.id !== e.pointerId) return
    const dx = e.clientX - d.x
    const dy = e.clientY - d.y
    if (!d.moved && Math.hypot(dx, dy) < 3) return
    if (!d.moved) {
      e.currentTarget.setPointerCapture(e.pointerId)
      setDragging(true)
    }
    d.moved = true
    motion.turnTo(dragTo(d.start, dx, dy, scale))
  }
  const endDrag = (e: ReactPointerEvent<SVGSVGElement>) => {
    const d = drag.current
    drag.current = null
    if (d?.moved) {
      setDragging(false)
      motion.restFor(2500)
    } else if (d && e.target === e.currentTarget) {
      onSelect(null) // a click on empty space closes the details
    }
  }

  return (
    <>
      <svg
        ref={frame}
        viewBox={`0 0 ${GLOBE_WIDTH} ${GLOBE_HEIGHT}`}
        className={cn(
          'block h-full w-full touch-none select-none',
          dragging ? 'cursor-grabbing' : 'cursor-grab',
        )}
        preserveAspectRatio="xMidYMid meet"
        role="img"
        aria-label={`Globe with ${markers.length} hosting locations; drag to turn it`}
        onPointerDown={onPointerDown}
        onPointerMove={onPointerMove}
        onPointerUp={endDrag}
        onPointerCancel={() => {
          drag.current = null
          setDragging(false)
        }}
      >
        <defs>
          <radialGradient id="globe-atmosphere">
            <stop offset="82%" stopColor="var(--map-glow)" stopOpacity="0" />
            <stop offset="90%" stopColor="var(--map-glow)" stopOpacity="0.35" />
            <stop offset="100%" stopColor="var(--map-glow)" stopOpacity="0" />
          </radialGradient>
          <radialGradient id="globe-ocean" cx="38%" cy="32%" r="75%">
            <stop offset="0%" stopColor="var(--map-ocean-light)" />
            <stop offset="100%" stopColor="var(--map-ocean)" />
          </radialGradient>
          <radialGradient id="globe-marker-glow">
            <stop offset="0%" stopColor="currentColor" stopOpacity="0.6" />
            <stop offset="100%" stopColor="currentColor" stopOpacity="0" />
          </radialGradient>
          <ModuleGradients modules={modules} />
        </defs>

        <StarField />
        <ModuleOrbitLines modules={modules} cx={CX} cy={CY} radius={RADIUS} />
        <ModuleOrbits
          modules={modules}
          cx={CX}
          cy={CY}
          radius={RADIUS}
          layer="back"
          seconds={motion.seconds}
        />
        <circle cx={CX} cy={CY} r={RADIUS * scale * 1.12} fill="url(#globe-atmosphere)" />
        <path
          d={path({ type: 'Sphere' }) ?? ''}
          fill="url(#globe-ocean)"
          className="globe-sphere"
        />
        <path
          d={path(geo.graticule) ?? ''}
          className="map-graticule"
          fill="none"
          strokeWidth={0.6}
        />
        <path d={path(geo.land) ?? ''} className="map-country" />
        {hostCountries.map((c) => (
          <path
            key={c.id}
            d={path(c.feature) ?? ''}
            className="map-country map-country-hosting"
            style={{ ['--host' as string]: severityColor[hosting.get(c.id)!] }}
          />
        ))}
        <path d={path(geo.borders) ?? ''} className="map-borders" fill="none" strokeWidth={0.5} />

        {placed.map((m) => (
          <GlobeMarkerDot
            key={m.index}
            marker={m}
            active={shown === m.index}
            onHover={onHover}
            onChoose={choose}
            onClose={() => onSelect(null)}
          />
        ))}
        {burst &&
          placed
            .filter((m) => m.index === burst.index)
            .map((m) => (
              <circle
                key={burst.key}
                cx={m.x}
                cy={m.y}
                r={14}
                fill="none"
                stroke={m.color}
                strokeWidth={2}
                className="globe-burst"
                onAnimationEnd={() => setBurst(null)}
              />
            ))}
        <ModuleOrbits
          modules={modules}
          cx={CX}
          cy={CY}
          radius={RADIUS}
          layer="front"
          seconds={motion.seconds}
        />
      </svg>
      {card &&
        renderCard({
          ...card,
          left: (card.x / GLOBE_WIDTH) * 100,
          top: (card.y / GLOBE_HEIGHT) * 100,
        })}
    </>
  )
}
