import { cleanup, render, screen } from '@testing-library/react'
import { afterEach, describe, expect, it } from 'vitest'
import { AlertChips, topSeverity } from './AlertChips'
import type { WatchListSummary } from './api'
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
  it('turns the summary and trends into panel numbers', () => {
    const trends = {
      days: ['2026-12-15', '2026-12-16'],
      assets: [4, 4],
      verified: [4, 4],
      groups: {},
      subdomains: [10, 12],
      addresses: [5, 5],
      openAlerts: [6, 4],
      urgentAlerts: [0, 0],
      newSubdomains: [1, 2],
    }
    const data = insightData(summary, trends)
    expect(data.networks).toEqual([{ name: 'Google LLC', value: 3 }])
    expect(data.newInRange).toBe(3)
    expect(data.alertsChange).toBe(-2)
    expect(insightData(summary, undefined)).toMatchObject({ newInRange: 0, alertsChange: 0 })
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
