import { useState } from 'react'
import type { PostureRating } from './overview-api'
import { MeterLegend, RiskMeter } from './RiskMeter'
import { gradeColor } from './severity'

/**
 * The organisation's security rating on the large meter, with its grade and the five bands. Hovering the panel
 * swings the needle again. Before the first scan the meter is grey and says why.
 */
export function PostureGauge({
  rating,
  openTotal,
  scannedModules,
}: {
  rating: PostureRating | null | undefined
  openTotal: number
  scannedModules: number
}) {
  const [replay, setReplay] = useState(0)

  return (
    <div
      className="flex h-full flex-col items-center justify-center gap-2 py-1"
      onMouseEnter={() => setReplay((r) => r + 1)}
    >
      <RiskMeter score={rating?.score} size="lg" replay={replay} className="max-w-[260px]" />
      {rating ? (
        <div className="flex items-center gap-2">
          <span
            className="grid size-7 place-items-center rounded-md font-display text-sm font-bold text-white shadow-sm"
            style={{ backgroundColor: gradeColor(rating.grade) }}
          >
            {rating.grade}
          </span>
          <span className="text-sm font-semibold">{rating.label}</span>
        </div>
      ) : (
        <span className="text-sm font-semibold text-muted-foreground">Awaiting first scan</span>
      )}
      <MeterLegend />
      <p className="text-center text-xs text-muted-foreground">
        {rating
          ? `${openTotal} open finding${openTotal === 1 ? '' : 's'} across ${scannedModules} scanned module${scannedModules === 1 ? '' : 's'}`
          : 'The rating appears when the first scan of your verified domains finishes.'}
      </p>
    </div>
  )
}
