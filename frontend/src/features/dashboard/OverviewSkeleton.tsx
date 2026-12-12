import { PanelSkeleton, Skeleton, SkeletonGroup } from '../../components/ui/Skeleton'
import { AreaSkeleton, FigureSkeleton, MeterSkeleton } from './skeleton-shapes'

const RISK_WIDTHS = ['82%', '64%', '74%', '58%', '70%']

/** The top of the overview while it loads, shaped like the real widgets: meter, severity tiles, trend, risks, modules. */
export function OverviewSkeleton() {
  return (
    <SkeletonGroup label="Loading the overview…" className="space-y-4">
      <div className="grid gap-4 xl:grid-cols-[320px_minmax(0,1fr)]">
        <PanelSkeleton>
          <div className="flex flex-col items-center gap-4 py-2">
            <MeterSkeleton size={200} />
            <div className="flex gap-3" aria-hidden="true">
              {[0, 1, 2].map((i) => (
                <Skeleton key={i} className="h-3 w-14 rounded-full" />
              ))}
            </div>
          </div>
        </PanelSkeleton>
        <PanelSkeleton>
          <SeverityTilesSkeleton />
        </PanelSkeleton>
      </div>

      <div className="grid gap-4 xl:grid-cols-[minmax(0,1fr)_380px]">
        <PanelSkeleton>
          <div className="mb-3 grid grid-cols-3 gap-3">
            <FigureSkeleton />
            <FigureSkeleton />
            <FigureSkeleton />
          </div>
          <AreaSkeleton className="h-40" />
        </PanelSkeleton>
        <PanelSkeleton>
          <ul className="space-y-3" aria-hidden="true">
            {RISK_WIDTHS.map((width, i) => (
              <li key={i} className="flex items-center gap-3">
                <Skeleton className="size-8 shrink-0 rounded-lg" />
                <div className="flex-1 space-y-1.5">
                  <Skeleton className="h-3" style={{ width }} />
                  <Skeleton className="h-2.5 w-28" />
                </div>
                <Skeleton className="h-5 w-14 rounded-full" />
              </li>
            ))}
          </ul>
        </PanelSkeleton>
      </div>

      <div className="pt-2">
        <Skeleton className="mb-3 h-3.5 w-32" />
        <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-3">
          {[0, 1, 2, 3, 4, 5].map((i) => (
            <ModuleCardSkeleton key={i} />
          ))}
        </div>
      </div>
    </SkeletonGroup>
  )
}

function SeverityTilesSkeleton() {
  return (
    <div className="flex flex-col gap-4" aria-hidden="true">
      <div className="grid grid-cols-2 gap-3 lg:grid-cols-4">
        {[0, 1, 2, 3].map((i) => (
          <div key={i} className="relative space-y-2 rounded-lg border border-border p-3 pl-4">
            <Skeleton className="absolute inset-y-0 left-0 w-1 rounded-none" />
            <Skeleton className="h-2.5 w-14" />
            <Skeleton className="h-8 w-12" />
            <Skeleton className="h-2.5 w-20" />
          </div>
        ))}
      </div>
      <Skeleton className="h-2.5 w-full rounded-full" />
      <div className="grid grid-cols-2 gap-3 border-t border-border pt-4 lg:grid-cols-4">
        {[0, 1, 2, 3].map((i) => (
          <div key={i} className="flex items-center gap-2">
            <Skeleton className="size-8 rounded-lg" />
            <FigureSkeleton />
          </div>
        ))}
      </div>
    </div>
  )
}

function ModuleCardSkeleton() {
  return (
    <div className="panel flex flex-col gap-3 p-4" aria-hidden="true">
      <div className="flex items-center gap-3">
        <Skeleton className="size-9 rounded-lg" />
        <div className="flex-1 space-y-1.5">
          <Skeleton className="h-3.5 w-32" />
          <Skeleton className="h-2.5 w-24" />
        </div>
        <Skeleton className="size-8 rounded-md" />
      </div>
      <MeterSkeleton size={140} />
      <div className="grid grid-cols-4 gap-2">
        {[0, 1, 2, 3].map((i) => (
          <Skeleton key={i} className="h-9 rounded-md" />
        ))}
      </div>
    </div>
  )
}
