import { PanelSkeleton, Skeleton, SkeletonGroup } from '../../components/ui/Skeleton'

const RUNWAY = ['22%', '78%', '46%']
const AGE = [130, 60, 34, 18]
const BAR_WIDTHS = ['92%', '74%', '60%', '46%', '34%']
const FOUND = [40, 62, 28, 80, 52, 70, 36]
const FIXED = [12, 0, 22, 8, 16, 4, 18]

/** The insights under the map while they load, shaped like the real charts: rings, bars, columns and a donut. */
export function InsightsSkeleton() {
  return (
    <SkeletonGroup label="Loading insights…" className="space-y-4">
      <div className="grid gap-4 xl:grid-cols-2">
        <PanelSkeleton>
          <div className="space-y-3" aria-hidden="true">
            <div className="grid grid-cols-3 gap-2">
              {[0, 1, 2].map((i) => (
                <Skeleton key={i} className="h-14 rounded-md" />
              ))}
            </div>
            {RUNWAY.map((width, i) => (
              <div key={i} className="grid grid-cols-[7rem_minmax(0,1fr)_2rem] items-center gap-3">
                <Skeleton className="h-3" />
                <Skeleton className="h-3 rounded-sm" style={{ width }} />
                <Skeleton className="h-3" />
              </div>
            ))}
          </div>
        </PanelSkeleton>
        <PanelSkeleton>
          <ul className="space-y-3" aria-hidden="true">
            {BAR_WIDTHS.map((width, i) => (
              <li key={i} className="grid grid-cols-[7rem_minmax(0,1fr)_2rem] items-center gap-3">
                <Skeleton className="h-3" />
                <Skeleton className="h-4 rounded-full" style={{ width }} />
                <Skeleton className="h-3" />
              </li>
            ))}
          </ul>
        </PanelSkeleton>
      </div>

      <div className="grid gap-4 xl:grid-cols-[minmax(0,1fr)_360px]">
        <PanelSkeleton>
          <div className="flex flex-col" aria-hidden="true">
            <div className="flex h-[120px] items-end gap-4 border-b-2 pb-1.5 border-border px-2">
              {FOUND.map((h, i) => (
                <Skeleton
                  key={i}
                  className="flex-1 rounded-b-none rounded-t-md"
                  style={{ height: h * 1.4 }}
                />
              ))}
            </div>
            <div className="flex h-[44px] items-start gap-4 px-2 pt-1.5">
              {FIXED.map((h, i) => (
                <Skeleton
                  key={i}
                  className="flex-1 rounded-b-md rounded-t-none"
                  style={{ height: h * 1.4, opacity: 0.6 }}
                />
              ))}
            </div>
          </div>
        </PanelSkeleton>
        <PanelSkeleton>
          <div className="flex h-40 items-end gap-4 border-b border-border px-2" aria-hidden="true">
            {AGE.map((h, i) => (
              <Skeleton
                key={i}
                className="flex-1 rounded-b-none rounded-t-sm"
                style={{ height: h }}
              />
            ))}
          </div>
        </PanelSkeleton>
      </div>
    </SkeletonGroup>
  )
}
