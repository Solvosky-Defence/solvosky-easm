import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { KpiCard } from './KpiCard'
import type { Kpi } from './kpi-data'

const kpi: Kpi = {
  key: 'subdomains',
  label: 'Subdomains found',
  value: 31,
  percent: 75,
  ringLabel: 'live',
  detail: '2 new · 10 inactive',
  series: [20, 25, 31],
  color: 'var(--cyan)',
  action: { kind: 'tab', group: 'subdomains' },
}

const days = ['2026-12-14', '2026-12-15', '2026-12-16']

afterEach(cleanup)

describe('KpiCard', () => {
  it('shows the ring, change and detail, and reacts to a click', () => {
    const onSelect = vi.fn()
    render(<KpiCard kpi={kpi} days={days} rangeDays={30} onSelect={onSelect} />)

    expect(screen.getByRole('img', { name: 'live: 75%' })).toBeTruthy()
    expect(screen.getByText('+11 in 30 days')).toBeTruthy()
    expect(screen.getByText('2 new · 10 inactive')).toBeTruthy()

    fireEvent.click(screen.getByRole('button', { name: /^Subdomains found: 31\./ }))
    expect(onSelect).toHaveBeenCalledOnce()
  })

  it('shows the day and value when the trend line is hovered', () => {
    render(<KpiCard kpi={kpi} days={days} rangeDays={30} />)
    const svg = screen.getByRole('img', { name: 'Subdomains found trend: 20 to 31' })
    svg.getBoundingClientRect = () => ({
      left: 0,
      width: 120,
      top: 0,
      height: 40,
      right: 120,
      bottom: 40,
      x: 0,
      y: 0,
      toJSON: () => ({}),
    })

    fireEvent.mouseMove(svg, { clientX: 119 })

    expect(screen.getByRole('status').textContent).toBe('16 Dec 2026: 31')
    fireEvent.mouseLeave(svg)
    expect(screen.queryByRole('status')).toBeNull()
  })

  it('is a plain card without an action', () => {
    render(<KpiCard kpi={{ ...kpi, action: { kind: 'none' } }} days={days} rangeDays={7} />)
    expect(screen.queryByRole('button')).toBeNull()
  })
})
