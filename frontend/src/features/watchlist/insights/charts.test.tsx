import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { afterEach, describe, expect, it } from 'vitest'
import { DiscoveryCombo } from './DiscoveryCombo'
import { NeonBars } from './NeonBars'
import { niceMax, shortDay, smoothLine, xLabelIndexes, yTicks } from './scale'
import { arcSpans, SeverityRadial, shareText } from './SeverityRadial'
import { TrendChart } from './TrendChart'

const days = ['2026-12-14', '2026-12-15', '2026-12-16']
const box = {
  left: 0,
  width: 520,
  top: 0,
  height: 200,
  right: 520,
  bottom: 200,
  x: 0,
  y: 0,
  toJSON: () => ({}),
}

afterEach(cleanup)

describe('insight chart scales', () => {
  it('rounds the y axis up to a readable top', () => {
    expect(niceMax(0)).toBe(4)
    expect(niceMax(31)).toBe(50)
    expect(niceMax(253)).toBe(500)
    expect(niceMax(180)).toBe(200)
    expect(yTicks(31)).toEqual([0, 13, 25, 38, 50])
  })

  it('picks x labels including both ends', () => {
    expect(xLabelIndexes(30)).toEqual([0, 7, 15, 22, 29])
    expect(xLabelIndexes(3)).toEqual([0, 1, 2])
    expect(shortDay('2026-12-06')).toBe('6 Dec')
  })

  it('never lets the smooth line dip below the floor', () => {
    const path = smoothLine(
      [
        { x: 0, y: 100 },
        { x: 10, y: 0 },
        { x: 20, y: 100 },
      ],
      100,
    )
    const ys = [...path.matchAll(/,(-?[\d.]+)/g)].map((m) => Number(m[1]))
    expect(Math.max(...ys)).toBeLessThanOrEqual(100)
  })
})

describe('TrendChart', () => {
  it('shows every series for the hovered day', () => {
    render(
      <TrendChart
        days={days}
        label="Open alerts over time"
        series={[
          { name: 'Open alerts', values: [5, 6, 7], color: 'red' },
          { name: 'Critical or high', values: [1, 2, 3], color: 'orange' },
        ]}
      />,
    )
    const svg = screen.getByRole('img', { name: /Open alerts over time/ })
    svg.getBoundingClientRect = () => box
    fireEvent.mouseMove(svg, { clientX: 515 })

    const tip = screen.getByRole('status')
    expect(tip.textContent).toContain('16 Dec 2026')
    expect(tip.textContent).toContain('Open alerts: 7')
    expect(tip.textContent).toContain('Critical or high: 3')
  })

  it('explains an empty trend', () => {
    render(<TrendChart days={[]} label="x" series={[]} />)
    expect(screen.getByText('Trend appears after the next scans')).toBeTruthy()
  })
})

describe('SeverityRadial', () => {
  const alerts = { critical: 5, high: 104, medium: 196, low: 1283, total: 1588 }

  it('fills the half-ring in order and keeps a visible arc for a small real count', () => {
    const spans = arcSpans(alerts)
    expect(spans[0]!.start).toBe(0)
    expect(spans[0]!.end - spans[0]!.start).toBeGreaterThanOrEqual(6)
    expect(spans[3]!.end).toBeCloseTo(180)
    expect(spans[3]!.end - spans[3]!.start).toBeGreaterThan(spans[2]!.end - spans[2]!.start)
    expect(arcSpans({ critical: 0, high: 0, medium: 0, low: 0, total: 0 })).toEqual([
      null,
      null,
      null,
      null,
    ])
    expect(arcSpans({ critical: 0, high: 0, medium: 0, low: 3, total: 3 })[3]).toEqual({
      start: 0,
      end: 180,
    })
  })

  it('shows "<1%" for a real count that rounds to zero', () => {
    expect(shareText(alerts, 'critical')).toBe('<1%')
    expect(shareText(alerts, 'low')).toBe('81%')
  })

  it('shows the total and the hovered level in the centre', () => {
    render(<SeverityRadial alerts={alerts} />)
    expect(screen.getByText('1,588')).toBeTruthy()

    fireEvent.mouseEnter(screen.getByText('High').closest('g')!)
    expect(screen.getAllByText('104').length).toBe(2) // centre and label
    expect(screen.queryByText('1,588')).toBeNull()
  })
})

describe('DiscoveryCombo', () => {
  it('shows live and found numbers for the hovered day', () => {
    const many = Array.from({ length: 30 }, (_, i) => `2026-11-${String(i + 1).padStart(2, '0')}`)
    const found = many.map((_, i) => (i === 29 ? 260 : 0))
    render(
      <DiscoveryCombo
        days={many}
        totals={many.map((_, i) => (i === 29 ? 260 : 0))}
        found={found}
      />,
    )
    expect(screen.getByText('1 Nov')).toBeTruthy()
    expect(screen.getByText('30 Nov')).toBeTruthy()

    const svg = screen.getByRole('img', {
      name: 'Live subdomains 0 to 260, 260 found in the range',
    })
    svg.getBoundingClientRect = () => ({ ...box, width: 560 })
    fireEvent.mouseMove(svg, { clientX: 540 })
    expect(screen.getByRole('status').textContent).toBe('30 Nov 2026Live: 260 · Found: 260')
  })

  it('asks to wait when there is only one day', () => {
    render(<DiscoveryCombo days={['2026-12-16']} totals={[3]} found={[3]} />)
    expect(screen.getByText('Trend appears after the next scans')).toBeTruthy()
  })
})

describe('NeonBars', () => {
  it('shows each value and the share of the hovered row', () => {
    render(
      <NeonBars
        unit="IPs"
        rows={[
          { name: 'Microsoft Corporation', value: 8 },
          { name: 'Google LLC', value: 2 },
        ]}
      />,
    )
    expect(screen.getByText('8')).toBeTruthy()
    fireEvent.mouseEnter(screen.getByTitle('Google LLC').closest('li')!)
    expect(screen.getByRole('status').textContent).toBe('20%')
  })

  it('says when there is nothing to show', () => {
    render(<NeonBars unit="IPs" rows={[]} />)
    expect(screen.getByText('No data yet')).toBeTruthy()
  })
})
