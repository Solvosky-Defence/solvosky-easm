import { Skeleton } from '../../components/ui/Skeleton'
import { cn } from '../../lib/cn'

// Loading shapes that look like the dashboard's own charts (a meter, a ring, a trend line), so the page shows what is
// coming instead of empty boxes. All are hidden from screen readers; the surrounding SkeletonGroup announces loading.

const SOFT = 'color-mix(in oklab, var(--foreground) 7%, transparent)'

/** A ring (donut or countdown) of the given size in pixels. */
export function RingSkeleton({ size, className }: { size: number; className?: string }) {
  return (
    <span
      aria-hidden="true"
      className={cn(
        'skeleton block shrink-0 rounded-full [mask:radial-gradient(circle,transparent_58%,#000_59%)]',
        className,
      )}
      style={{ width: size, height: size }}
    />
  )
}

/** The top half of a ring, like the risk meter, with a needle stub and the score under it. */
export function MeterSkeleton({ size }: { size: number }) {
  return (
    <div className="flex flex-col items-center gap-2" aria-hidden="true">
      <div className="relative overflow-hidden" style={{ width: size, height: size / 2 }}>
        <RingSkeleton size={size} />
        <span
          className="absolute bottom-0 left-1/2 h-1 origin-left -rotate-[35deg] rounded-full"
          style={{ width: size * 0.36, backgroundColor: SOFT }}
        />
      </div>
      <Skeleton className="h-6 w-14" />
    </div>
  )
}

/** A smooth trend line with its soft area and grid lines, like the open findings trend. */
export function AreaSkeleton({ className }: { className?: string }) {
  return (
    <svg
      viewBox="0 0 600 160"
      preserveAspectRatio="none"
      className={cn('w-full motion-safe:animate-pulse', className)}
      aria-hidden="true"
    >
      {[40, 80, 120].map((y) => (
        <line key={y} x1="0" x2="600" y1={y} y2={y} stroke={SOFT} strokeDasharray="4 6" />
      ))}
      <path
        d="M0 120 C60 112 90 92 150 96 S250 64 310 72 S420 40 470 52 S560 30 600 36 L600 160 L0 160 Z"
        fill={SOFT}
      />
      <path
        d="M0 120 C60 112 90 92 150 96 S250 64 310 72 S420 40 470 52 S560 30 600 36"
        fill="none"
        stroke={SOFT}
        strokeWidth="3"
      />
    </svg>
  )
}

/** A short label and a bigger number, like a key figure. */
export function FigureSkeleton() {
  return (
    <div className="space-y-1.5" aria-hidden="true">
      <Skeleton className="h-2.5 w-20" />
      <Skeleton className="h-5 w-12" />
    </div>
  )
}
