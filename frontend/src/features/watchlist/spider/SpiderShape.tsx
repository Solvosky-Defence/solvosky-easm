/** Spiders are drawn this much larger than their base shape so they read clearly over the map. */
const SPIDER_SCALE = 1.6

/**
 * A small spider drawn heading along +x (so a path's direction turns it), legs moving while it walks. The legs stop
 * for reduced motion (CSS).
 */
export function SpiderShape({ size = 1 }: { size?: number }) {
  const scale = size * SPIDER_SCALE
  const legs = [-1, 1].map((side) => (
    <g key={side} className={side < 0 ? 'spider-legs' : 'spider-legs spider-legs-alt'}>
      {[-5, -1.5, 2, 5].map((x, i) => (
        <path
          key={x}
          d={`M${x * 0.35},0 Q${x},${side * (5 + i)} ${x + (i < 2 ? -3 : 3)},${side * (9 + (i % 2))}`}
          fill="none"
          stroke="currentColor"
          strokeWidth={1.1}
          strokeLinecap="round"
        />
      ))}
    </g>
  ))

  return (
    <g transform={`scale(${scale})`} className="spider-body" filter="url(#spider-red-glow)">
      {legs}
      <ellipse cx={-4.5} cy={0} rx={5.2} ry={3.8} fill="currentColor" />
      <circle cx={2} cy={0} r={2.4} fill="currentColor" />
      <circle cx={3.3} cy={-0.9} r={0.5} fill="var(--card)" />
      <circle cx={3.3} cy={0.9} r={0.5} fill="var(--card)" />
    </g>
  )
}
