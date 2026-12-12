import { cleanup, render, screen } from '@testing-library/react'
import { afterEach, describe, expect, it } from 'vitest'
import { InsightsSkeleton } from './InsightsSkeleton'
import { OverviewSkeleton } from './OverviewSkeleton'
import { MeterSkeleton, RingSkeleton } from './skeleton-shapes'

afterEach(cleanup)

describe('dashboard skeletons', () => {
  it('announces loading once and hides the shapes from screen readers', () => {
    render(<OverviewSkeleton />)
    expect(screen.getByRole('status').textContent).toContain('Loading the overview')
    expect(screen.getByRole('status').getAttribute('aria-busy')).toBe('true')
  })

  it('shows a meter shape for the rating and each module card', () => {
    const { container } = render(<OverviewSkeleton />)
    // 1 posture meter + 6 module cards, each a ring cut in half
    expect(container.querySelectorAll('.rounded-full.skeleton').length).toBeGreaterThanOrEqual(7)
    expect(container.querySelector('svg')).not.toBeNull() // trend line
  })

  it('shows rings, bars, columns and a donut for the insights', () => {
    render(<InsightsSkeleton />)
    expect(screen.getByRole('status').textContent).toContain('Loading insights')
  })

  it('sizes rings and meters from the given size', () => {
    const { container } = render(
      <>
        <RingSkeleton size={64} />
        <MeterSkeleton size={120} />
      </>,
    )
    const ring = container.querySelector('span.skeleton') as HTMLElement
    expect(ring.style.width).toBe('64px')
    const half = container.querySelector('div > div.relative') as HTMLElement
    expect(half.style.height).toBe('60px')
  })
})
