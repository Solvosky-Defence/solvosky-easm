import { cleanup, render, screen } from '@testing-library/react'
import { afterEach, describe, expect, it } from 'vitest'
import { AlertChips, topSeverity } from './AlertChips'
import type { WatchListSummary } from './api'
import { exposureTiles } from './ExposureStrip'
import { insightData } from './InsightPanels'

const summary: WatchListSummary = {
  identifiers: 4,
  verified: 4,
  pending: 0,
  rejected: 0,
  subdomains: 12,
  newSubdomains: 2,
  inactiveSubdomains: 1,
  addresses: 5,
  groups: {},
  subdomainsListed: 12,
  openAlerts: { critical: 0, high: 0, medium: 3, low: 1, total: 4 },
  discovery: [
    { date: '2026-12-14', subdomains: 2 },
    { date: '2026-12-15', subdomains: 1 },
  ],
  networks: [{ name: 'Google LLC', count: 3 }],
  countries: [{ name: 'United States', count: 3 }],
}

afterEach(cleanup)

describe('watch list insights', () => {
  it('turns the summary into chart data', () => {
    const data = insightData(summary)
    expect(data.discovery).toEqual([
      { name: '2026-12-14', value: 2 },
      { name: '2026-12-15', value: 1 },
    ])
    expect(data.alerts.map((a) => a.name)).toEqual(['critical', 'high', 'medium', 'low'])
    expect(data.networks).toEqual([{ name: 'Google LLC', value: 3 }])
    expect(data.newThisMonth).toBe(3)
  })

  it('builds the exposure tiles with coverage and urgency', () => {
    const tiles = exposureTiles(summary)
    expect(tiles.map((t) => t.value)).toEqual(['12', '5', '4', '100%'])
    expect(tiles[2]?.detail).toBe('No critical or high alerts')
    expect(tiles[1]?.detail).toBe('1 network · 1 country')
  })

  it('shows only the severities that have alerts, with full labels', () => {
    render(<AlertChips counts={{ critical: 2, high: 0, medium: 1, low: 0, total: 3 }} />)
    expect(screen.getByTitle('2 Critical')).toBeTruthy()
    expect(screen.getByTitle('1 Medium')).toBeTruthy()
    expect(screen.queryByTitle(/High/)).toBeNull()
    expect(topSeverity({ critical: 0, high: 1, medium: 5, low: 0, total: 6 })).toBe('high')
    expect(topSeverity(null)).toBeNull()
  })
})
