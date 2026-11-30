import {
  AppWindow,
  Cloud,
  Mail,
  Radar,
  Server,
  Share2,
  ShieldCheck,
  Smartphone,
} from 'lucide-react'
import type { LucideIcon } from 'lucide-react'
import { useEffect, useMemo, useState } from 'react'

/**
 * Live illustration for the sign-in pages: the attack surface (web, cloud, servers, mail, mobile, network) orbiting
 * a protected globe that is being scanned, with a rolling feed of example findings.
 *
 * Pure SVG/CSS (no images, no animation library), cheap to render. Everything stops for people who ask their
 * system to reduce motion. The feed shows illustrative examples on reserved example domains – never real data.
 */

const ORBIT: { icon: LucideIcon; angle: number; label: string }[] = [
  { icon: Cloud, angle: -90, label: 'Cloud' },
  { icon: Server, angle: -38, label: 'Servers' },
  { icon: Mail, angle: 10, label: 'Email' },
  { icon: Smartphone, angle: 58, label: 'Mobile apps' },
  { icon: Share2, angle: 122, label: 'Network' },
  { icon: ShieldCheck, angle: 170, label: 'Certificates' },
  { icon: AppWindow, angle: 218, label: 'Web' },
]

type Severity = 'critical' | 'high' | 'medium' | 'info'

const FEED: { text: string; target: string; severity: Severity }[] = [
  { text: 'Subdomain discovered', target: 'api.example.com', severity: 'info' },
  { text: 'Port 3389/tcp exposed', target: '203.0.113.24', severity: 'critical' },
  { text: 'TLS certificate expires in 9 days', target: 'shop.example.com', severity: 'medium' },
  { text: 'Look-alike domain registered', target: 'examp1e-login.com', severity: 'high' },
  { text: 'Outdated web server version', target: 'portal.example.com', severity: 'high' },
  { text: 'DMARC policy missing', target: 'mail.example.com', severity: 'medium' },
  { text: 'Leaked credential found', target: 'dark-web monitor', severity: 'critical' },
  { text: 'New cloud storage bucket found', target: 'assets.example.com', severity: 'info' },
]

const SEVERITY_STYLE: Record<Severity, string> = {
  critical: 'bg-[#e02028]/20 text-[#ff6b70] ring-[#e02028]/40',
  high: 'bg-orange-500/15 text-orange-300 ring-orange-500/30',
  medium: 'bg-yellow-500/15 text-yellow-200 ring-yellow-500/25',
  info: 'bg-sky-500/15 text-sky-300 ring-sky-500/25',
}

/** Threat "pings" on the globe (x, y in globe coordinates, delay in seconds). */
const PINGS = [
  { x: -62, y: -40, delay: 0 },
  { x: 48, y: 18, delay: 1.3 },
  { x: -18, y: 76, delay: 2.6 },
  { x: 86, y: -66, delay: 3.7 },
  { x: -96, y: 34, delay: 4.9 },
]

const GLOBE_R = 150
/** Width of one repeat of the dotted "map"; the map scrolls by this much per cycle and loops seamlessly. */
const MAP_PERIOD = 360

function usePrefersReducedMotion(): boolean {
  const [reduced, setReduced] = useState(
    () =>
      typeof window !== 'undefined' &&
      (window.matchMedia?.('(prefers-reduced-motion: reduce)').matches ?? false),
  )
  useEffect(() => {
    const media = window.matchMedia?.('(prefers-reduced-motion: reduce)')
    if (!media) return undefined
    const update = () => setReduced(media.matches)
    media.addEventListener('change', update)
    return () => media.removeEventListener('change', update)
  }, [])
  return reduced
}

/** Dotted "continents": a deterministic pattern, two periods wide so the scroll can loop without a seam. */
function mapDots(gap: number) {
  const dots: { x: number; y: number; land: boolean }[] = []
  let row = 0
  for (let y = -GLOBE_R; y <= GLOBE_R; y += gap, row++) {
    let col = 0
    for (let x = -GLOBE_R; x < -GLOBE_R + MAP_PERIOD * 2; x += gap, col++) {
      const u = ((x + GLOBE_R) % MAP_PERIOD) / MAP_PERIOD // repeats every period
      const land =
        Math.sin(u * Math.PI * 4) * Math.cos(y * 0.05) +
          Math.sin(u * Math.PI * 6 + y * 0.03) * 0.8 >
        0.35
      // Keep every land dot but only a sparse grid of "ocean" dots: about 1,000 dots in total stay light to animate.
      if (land || (row % 2 === 0 && col % 2 === 0)) dots.push({ x, y, land })
    }
  }
  return dots
}

function waveDots(width: number, rows: number) {
  const dots: { x: number; y: number; r: number; o: number }[] = []
  for (let row = 0; row < rows; row++) {
    for (let x = 0; x <= width; x += 9) {
      const y = 40 + row * 9 + Math.sin(x / 90 + row * 0.45) * 18
      dots.push({ x, y, r: 1.1 + row * 0.08, o: 0.12 + (row / rows) * 0.5 })
    }
  }
  return dots
}

export function AuthHero() {
  const reduced = usePrefersReducedMotion()
  const dots = useMemo(() => mapDots(10), [])
  const waves = useMemo(() => waveDots(900, 9), [])

  return (
    <div className="relative flex h-full w-full select-none flex-col" aria-hidden="true">
      {/* Headline */}
      <div className="relative z-10 max-w-md pt-2">
        <p className="inline-flex items-center gap-2 rounded-full border border-white/10 bg-white/5 px-3 py-1 text-[11px] font-semibold uppercase tracking-[0.16em] text-white/70">
          <span className="relative flex size-2">
            <span className="auth-anim absolute inline-flex size-full animate-ping rounded-full bg-brand opacity-70" />
            <span className="relative inline-flex size-2 rounded-full bg-brand" />
          </span>
          External Attack Surface Management
        </p>
        <h2 className="mt-4 text-[30px] font-bold leading-tight tracking-tight text-white xl:text-[36px]">
          See your attack surface <span className="text-brand">the way attackers do.</span>
        </h2>
        <p className="mt-3 text-sm leading-relaxed text-white/55">
          Continuous discovery of domains, cloud assets and exposed services – with risks found and
          fixed before they are exploited.
        </p>
      </div>

      {/* Globe scene */}
      <div className="pointer-events-none relative flex min-h-0 flex-1 items-center justify-center">
        <div className="relative my-4 aspect-square h-[min(calc(100%-2rem),540px)] max-w-full">
          <svg
            viewBox="-280 -280 560 560"
            className="absolute inset-0 h-full w-full overflow-visible"
          >
            <defs>
              <radialGradient id="ah-globe" cx="38%" cy="32%" r="75%">
                <stop offset="0%" stopColor="#26272c" />
                <stop offset="70%" stopColor="#0d0d0f" />
                <stop offset="100%" stopColor="#050506" />
              </radialGradient>
              {/* Darkens the globe edge so the flat scrolling map reads as a sphere. */}
              <radialGradient id="ah-shade" cx="42%" cy="38%" r="62%">
                <stop offset="45%" stopColor="#000" stopOpacity="0" />
                <stop offset="100%" stopColor="#000" stopOpacity="0.85" />
              </radialGradient>
              <radialGradient id="ah-halo" r="50%">
                <stop offset="55%" stopColor="var(--brand)" stopOpacity="0.35" />
                <stop offset="100%" stopColor="var(--brand)" stopOpacity="0" />
              </radialGradient>
              <linearGradient id="ah-sweep" x1="0" y1="0" x2="1" y2="0">
                <stop offset="0%" stopColor="var(--brand)" stopOpacity="0" />
                <stop offset="100%" stopColor="var(--brand)" stopOpacity="0.45" />
              </linearGradient>
              <linearGradient id="ah-shield" x1="0" y1="0" x2="0" y2="1">
                <stop offset="0%" stopColor="#1c1d21" />
                <stop offset="100%" stopColor="#060607" />
              </linearGradient>
              <linearGradient id="ah-shield-edge" x1="0" y1="0" x2="1" y2="1">
                <stop offset="0%" stopColor="#ff5a60" />
                <stop offset="100%" stopColor="#9e0f16" />
              </linearGradient>
              <clipPath id="ah-globe-clip">
                <circle r={GLOBE_R} />
              </clipPath>
              <filter id="ah-glow" x="-50%" y="-50%" width="200%" height="200%">
                <feGaussianBlur stdDeviation="6" result="blur" />
                <feMerge>
                  <feMergeNode in="blur" />
                  <feMergeNode in="SourceGraphic" />
                </feMerge>
              </filter>
              <path id="ah-orbit" d="M 235 0 A 235 235 0 1 1 -235 0 A 235 235 0 1 1 235 0" />
            </defs>

            {/* Halo, pulses going out from the shield, orbit ring */}
            <circle r="220" fill="url(#ah-halo)" opacity="0.55" />
            {!reduced &&
              [0, 1.5, 3].map((begin) => (
                <circle
                  key={begin}
                  r="160"
                  fill="none"
                  stroke="var(--brand)"
                  strokeWidth="1.5"
                  opacity="0"
                >
                  <animate
                    attributeName="r"
                    from="160"
                    to="275"
                    dur="4.5s"
                    begin={`${begin}s`}
                    repeatCount="indefinite"
                  />
                  <animate
                    attributeName="opacity"
                    from="0.55"
                    to="0"
                    dur="4.5s"
                    begin={`${begin}s`}
                    repeatCount="indefinite"
                  />
                </circle>
              ))}
            <circle
              r="235"
              fill="none"
              stroke="var(--brand)"
              strokeOpacity="0.55"
              strokeWidth="1.5"
              filter="url(#ah-glow)"
            />
            <g>
              <circle
                r="235"
                fill="none"
                stroke="var(--brand)"
                strokeOpacity="0.35"
                strokeWidth="1"
                strokeDasharray="2 10"
              />
              {!reduced && (
                <animateTransform
                  attributeName="transform"
                  type="rotate"
                  from="0"
                  to="360"
                  dur="60s"
                  repeatCount="indefinite"
                />
              )}
            </g>

            {/* Data packets travelling along the orbit */}
            {!reduced &&
              [
                { dur: 9, begin: 0 },
                { dur: 9, begin: 3 },
                { dur: 13, begin: 1.5 },
              ].map((p) => (
                <circle key={`${p.dur}-${p.begin}`} r="4" fill="#ff5a60" filter="url(#ah-glow)">
                  <animateMotion dur={`${p.dur}s`} begin={`${p.begin}s`} repeatCount="indefinite">
                    <mpath href="#ah-orbit" />
                  </animateMotion>
                </circle>
              ))}

            {/* Globe: scrolling dotted map, latitude lines, radar sweep, threat pings */}
            <circle
              r={GLOBE_R + 5}
              fill="url(#ah-globe)"
              stroke="var(--brand)"
              strokeOpacity="0.6"
              strokeWidth="2"
              filter="url(#ah-glow)"
            />
            <g clipPath="url(#ah-globe-clip)">
              <g>
                {dots.map((d) => (
                  <circle
                    key={`${d.x},${d.y}`}
                    cx={d.x}
                    cy={d.y}
                    r="1.6"
                    fill="#f4f4f5"
                    opacity={d.land ? 0.85 : 0.2}
                  />
                ))}
                {!reduced && (
                  <animateTransform
                    attributeName="transform"
                    type="translate"
                    from="0 0"
                    to={`${-MAP_PERIOD} 0`}
                    dur="48s"
                    repeatCount="indefinite"
                  />
                )}
              </g>
              {[-90, -45, 0, 45, 90].map((lat) => (
                <ellipse
                  key={lat}
                  cy={lat * 1.3}
                  rx={Math.cos((lat * Math.PI) / 180) * 152}
                  ry="14"
                  fill="none"
                  stroke="var(--brand)"
                  strokeOpacity="0.16"
                />
              ))}
              <circle r={GLOBE_R} fill="url(#ah-shade)" />

              {!reduced && (
                <g>
                  <path
                    d={`M0 0 L${GLOBE_R} 0 A${GLOBE_R} ${GLOBE_R} 0 0 0 ${(GLOBE_R * Math.cos(-0.7)).toFixed(1)} ${(GLOBE_R * Math.sin(-0.7)).toFixed(1)} Z`}
                    fill="url(#ah-sweep)"
                  />
                  <line
                    x1="0"
                    y1="0"
                    x2={GLOBE_R}
                    y2="0"
                    stroke="#ff5a60"
                    strokeOpacity="0.8"
                    strokeWidth="1.5"
                  />
                  <animateTransform
                    attributeName="transform"
                    type="rotate"
                    from="0"
                    to="360"
                    dur="7s"
                    repeatCount="indefinite"
                  />
                </g>
              )}

              {PINGS.map((p) => (
                <g key={`${p.x},${p.y}`} transform={`translate(${p.x} ${p.y})`}>
                  <circle r="3.5" fill="#ff5a60">
                    {!reduced && (
                      <animate
                        attributeName="opacity"
                        values="0;1;1;0"
                        keyTimes="0;0.1;0.7;1"
                        dur="6s"
                        begin={`${p.delay}s`}
                        repeatCount="indefinite"
                      />
                    )}
                  </circle>
                  {!reduced && (
                    <circle r="3" fill="none" stroke="#ff5a60" strokeWidth="1.5" opacity="0">
                      <animate
                        attributeName="r"
                        values="3;20"
                        dur="2s"
                        begin={`${p.delay}s`}
                        repeatCount="indefinite"
                      />
                      <animate
                        attributeName="opacity"
                        values="0.9;0"
                        dur="2s"
                        begin={`${p.delay}s`}
                        repeatCount="indefinite"
                      />
                    </circle>
                  )}
                </g>
              ))}
            </g>

            {/* Shield */}
            <g filter="url(#ah-glow)">
              <path
                d="M0 -118 L92 -84 C92 -4 62 58 0 104 C-62 58 -92 -4 -92 -84 Z"
                fill="url(#ah-shield)"
                fillOpacity="0.92"
                stroke="url(#ah-shield-edge)"
                strokeWidth="9"
                strokeLinejoin="round"
              />
              {!reduced && (
                <animate
                  attributeName="opacity"
                  values="0.85;1;0.85"
                  dur="3.5s"
                  repeatCount="indefinite"
                />
              )}
            </g>
            <path
              d="M0 -100 L76 -72 C76 -6 50 46 0 84 C-50 46 -76 -6 -76 -72 Z"
              fill="none"
              stroke="#ffffff"
              strokeOpacity="0.08"
              strokeWidth="2"
            />
          </svg>

          {/* Logo inside the shield */}
          <img
            src="/brand/solvosky-dark-icon.png"
            alt=""
            draggable={false}
            className="absolute left-1/2 top-1/2 w-[17%] -translate-x-1/2 -translate-y-[62%] drop-shadow-[0_0_18px_rgba(224,32,40,0.55)]"
          />

          {/* Attack-surface tiles on the orbit: they float and light up one after another */}
          {ORBIT.map(({ icon: Icon, angle, label }, i) => {
            const rad = (angle * Math.PI) / 180
            return (
              <span
                key={label}
                className="absolute w-[15%] -translate-x-1/2 -translate-y-1/2"
                style={{
                  left: `${50 + Math.cos(rad) * 42}%`,
                  top: `${50 + Math.sin(rad) * 42}%`,
                  aspectRatio: '1',
                }}
              >
                <span
                  className="auth-anim auth-tile grid size-full place-items-center rounded-2xl border border-white/10 bg-gradient-to-b from-[#232429] to-[#101113] text-white"
                  style={{ animationDelay: `${i * 0.35}s, ${i * 0.6}s` }}
                >
                  <Icon className="size-[45%]" strokeWidth={1.6} />
                </span>
              </span>
            )
          })}

          {/* Pedestal */}
          <div className="absolute -bottom-[4%] left-1/2 h-[9%] w-[62%] -translate-x-1/2 rounded-[50%] bg-gradient-to-b from-[#26272c] to-[#08080a] shadow-[0_-6px_40px_-6px_rgba(224,32,40,0.75)] ring-1 ring-brand/60" />
        </div>
      </div>

      {/* Live findings feed */}
      <LiveFeed reduced={reduced} />

      {/* Dotted waves */}
      <svg
        viewBox="0 0 900 140"
        preserveAspectRatio="none"
        className="pointer-events-none absolute inset-x-0 -bottom-6 -z-10 h-[20%] w-full"
      >
        {waves.map((d, i) => (
          <circle key={i} cx={d.x} cy={d.y} r={d.r} fill="var(--brand)" opacity={d.o} />
        ))}
      </svg>
    </div>
  )
}

function LiveFeed({ reduced }: { reduced: boolean }) {
  const [tick, setTick] = useState(0)

  useEffect(() => {
    if (reduced) return undefined
    const id = window.setInterval(() => setTick((t) => t + 1), 2200)
    return () => window.clearInterval(id)
  }, [reduced])

  // The newest three entries, newest on top.
  const rows = [0, 1, 2].map((offset) => {
    const index = (((tick - offset) % FEED.length) + FEED.length) % FEED.length
    return { key: tick - offset, ...FEED[index] }
  })

  return (
    <div className="relative z-10 mx-auto w-full max-w-[460px] rounded-2xl border border-white/10 bg-[#0d0d10]/80 p-4 shadow-2xl backdrop-blur-md">
      <div className="mb-3 flex items-center justify-between">
        <p className="flex items-center gap-2 text-[11px] font-semibold uppercase tracking-[0.14em] text-white/70">
          <Radar className="size-3.5 text-brand" aria-hidden="true" />
          Live attack-surface scan
        </p>
        <span className="flex items-center gap-1.5 text-[10px] font-medium text-emerald-300">
          <span className="auth-anim size-1.5 animate-pulse rounded-full bg-emerald-400" />
          Monitoring
        </span>
      </div>
      <ul className="space-y-2">
        {rows.map((row, i) => (
          <li
            key={row.key}
            className={`flex items-center gap-2.5 ${i === 0 ? 'auth-anim auth-feed-row' : ''}`}
            style={{ opacity: 1 - i * 0.28 }}
          >
            <span
              className={`w-[58px] shrink-0 rounded-md px-1.5 py-0.5 text-center text-[9px] font-bold uppercase tracking-wide ring-1 ${SEVERITY_STYLE[row.severity]}`}
            >
              {row.severity}
            </span>
            <span className="min-w-0 truncate text-[12px] text-white/85">
              {row.text}
              <span className="font-mono text-[11px] text-white/40"> · {row.target}</span>
            </span>
          </li>
        ))}
      </ul>
      <p className="mt-3 text-[9px] text-white/30">Illustration · example findings</p>
    </div>
  )
}
