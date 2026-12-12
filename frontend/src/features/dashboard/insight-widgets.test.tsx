import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { afterEach, describe, expect, it } from 'vitest'
import { BigStat } from './BigStat'
import { ChangesChart } from './ChangesChart'
import { ringSegments } from './insight-charts'
import { RingGauge } from './RingGauge'

afterEach(cleanup)

const none = { critical: 0, high: 0, medium: 0, low: 0, total: 0 }

describe('insight widgets', () => {
  it('shows a key figure with its label and hint', () => {
    const { container } = render(
      <dl>
        <BigStat value={12} label="Found" hint="new findings" color="red" />
      </dl>,
    )
    expect(container.querySelector('dt')!.textContent).toBe('Found')
    expect(container.querySelector('dd')!.textContent).toContain('12')
    expect(screen.getByText('new findings')).toBeTruthy()
  })

  it('splits a ring into arcs with gaps that fit the circle', () => {
    const arcs = ringSegments([1, 0, 1], 0.02)
    expect(arcs.map((a) => a.index)).toEqual([0, 2])
    expect(arcs[0]!.length).toBeCloseTo(0.48)
    expect(arcs[1]!.start).toBeCloseTo(0.5)
    expect(ringSegments([5])).toEqual([{ index: 0, start: 0, length: 1 }])
    expect(ringSegments([0, 0])).toEqual([])
  })

  it('draws a status ring with its total and legend', () => {
    render(
      <RingGauge
        value={3}
        caption="to renew"
        badge={{ text: '1 urgent', color: 'red' }}
        parts={[
          { label: '7 days', value: 1, color: 'red' },
          { label: 'Later', value: 2, color: 'teal' },
        ]}
      />,
    )
    expect(screen.getByRole('img', { name: 'to renew: 7 days 1, Later 2' })).toBeTruthy()
    expect(screen.getByText('1 urgent')).toBeTruthy()
    fireEvent.mouseEnter(screen.getByText('Later'))
    expect(screen.getByRole('status').textContent).toContain('2')
  })

  it('marks the hovered day on both lines', () => {
    render(
      <ChangesChart
        days={[
          { day: '2026-12-11', found: { ...none, high: 2, total: 2 }, fixed: 1 },
          { day: '2026-12-12', found: none, fixed: 0 },
        ]}
      />,
    )
    expect(screen.getByRole('img', { name: 'Last 7 days: 2 found, 1 fixed' })).toBeTruthy()
    expect(screen.getByText('0 found')).toBeTruthy() // today is marked first
    fireEvent.mouseEnter(screen.getByText(/11/))
    expect(screen.getByText('2 found')).toBeTruthy()
    expect(screen.getByText('1 fixed')).toBeTruthy()
  })
})
