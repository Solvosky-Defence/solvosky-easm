import { cleanup, render, screen } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { ScanSummary } from './history-api'
import { ScanSummaryPanel, formatSeconds } from './ScanSummaryPanel'

const state: { data?: ScanSummary } = {}

vi.mock('./history-api', () => ({
  useScanSummary: () => ({ data: state.data, isLoading: false, error: null, refetch: vi.fn() }),
}))
vi.mock('../use-module-options', () => ({
  useModuleOptions: () => ({
    options: [],
    isLoading: false,
    nameOf: (code: string) => (code === 'assetscope' ? 'Asset Radar' : code),
  }),
}))

afterEach(cleanup)

describe('ScanSummaryPanel', () => {
  it('shows totals by result and one line per module, counts only', () => {
    state.data = {
      total: 24,
      succeeded: 20,
      partial: 1,
      failed: 2,
      cancelled: 1,
      skipped: 0,
      active: 0,
      thisMonth: 6,
      lastScanAt: '2026-12-14T06:30:00Z',
      modules: [
        {
          moduleCode: 'assetscope',
          scans: 24,
          succeeded: 20,
          failed: 2,
          lastScanAt: '2026-12-14T06:30:00Z',
          lastStatus: 'Succeeded',
          averageSeconds: 200,
          findingsOpened: 7,
          findingsResolved: 3,
        },
      ],
    }

    render(<ScanSummaryPanel organizationId="o1" />)

    expect(screen.getByText('Total scans')).toBeTruthy()
    expect(screen.getAllByText('24').length).toBeGreaterThan(0)
    expect(screen.getByText('Asset Radar')).toBeTruthy()
    expect(screen.getByText('3 min 20 s')).toBeTruthy()
    expect(screen.getByText('7 / 3')).toBeTruthy()
  })

  it('formats run times', () => {
    expect(formatSeconds(45)).toBe('45 s')
    expect(formatSeconds(65)).toBe('1 min 05 s')
    expect(formatSeconds(null)).toBe('—')
  })
})
