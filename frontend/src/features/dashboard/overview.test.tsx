import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ActivityTrend } from './ActivityTrend'
import { ModulePostureCard } from './ModulePostureCard'
import type { ModulePosture, Overview } from './overview-api'
import { PostureGauge } from './PostureGauge'
import { SeverityOverview } from './SeverityOverview'
import { TopRisks } from './TopRisks'

// Reduced motion: numbers show their final value at once, so the tests read real values.
beforeEach(() => {
  vi.stubGlobal('matchMedia', (query: string) => ({
    matches: query.includes('reduce'),
    media: query,
  }))
})
afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})

const counts = { critical: 1, high: 2, medium: 3, low: 4, total: 10 }

const module: ModulePosture = {
  code: 'vulnintel',
  name: 'VulnIntel',
  description: 'Known vulnerabilities',
  iconKey: 'vulnintel',
  routeKey: 'vulnintel',
  status: 'Active',
  firstPage: 'vulnerabilities',
  rating: { score: 64, grade: 'D', label: 'Weak' },
  open: counts,
  lastScanAt: new Date().toISOString(),
}

const overview: Overview = {
  rating: { score: 64, grade: 'D', label: 'Weak' },
  open: counts,
  assets: 37,
  newLast7Days: 5,
  resolvedLast30Days: 8,
  lastScanAt: new Date().toISOString(),
  modules: [module],
  trend: [
    { day: '2026-12-11', opened: 2, resolved: 0, open: { ...counts, low: 2, total: 8 } },
    { day: '2026-12-12', opened: 1, resolved: 3, open: counts },
  ],
  topRisks: [
    {
      id: '1',
      reference: 'VI-CV-2612-0001',
      title: 'CVE-2021-41773 in Apache',
      severity: 'Critical',
      moduleCode: 'vulnintel',
      subModuleCode: 'vulnerabilities',
      firstSeenAt: new Date().toISOString(),
    },
  ],
}

describe('overview widgets', () => {
  it('shows the rating on the meter with its grade, or why there is none yet', () => {
    render(<PostureGauge rating={overview.rating} openTotal={10} scannedModules={3} />)
    const meter = screen.getByRole('img')
    expect(meter.getAttribute('aria-label')).toBe('Rating 64 out of 100 (Weak)')
    expect(meter.textContent).toContain('64')
    expect(screen.getAllByText('Weak').length).toBe(2) // the grade and the legend
    expect(screen.getByText('10 open findings across 3 scanned modules')).toBeTruthy()
    cleanup()

    render(<PostureGauge rating={null} openTotal={0} scannedModules={0} />)
    expect(screen.getByText('Awaiting first scan')).toBeTruthy()
  })

  it('lists the open findings by severity and the key numbers', () => {
    render(<SeverityOverview overview={overview} />)
    expect(screen.getByLabelText('Critical 1, High 2, Medium 3, Low 4')).toBeTruthy()
    expect(screen.getAllByText('37').length).toBeGreaterThan(0)
    expect(screen.getByText('Fixed in 30 days')).toBeTruthy()
  })

  it('draws the open findings trend and explains a day on hover', () => {
    render(<ActivityTrend trend={overview.trend} />)
    const chart = screen.getByRole('img')
    expect(chart.getAttribute('aria-label')).toBe(
      'Open findings over the last 30 days: 10 open now, 3 found, 3 fixed',
    )

    vi.spyOn(chart, 'getBoundingClientRect').mockReturnValue({ left: 0, width: 720 } as DOMRect)
    fireEvent.mouseMove(chart, { clientX: 700 })
    const tip = screen.getByRole('status')
    expect(tip.textContent).toContain('Critical1')
    expect(tip.textContent).toContain('Fixed 3')
  })

  it('links each top risk to its module page', () => {
    render(
      <MemoryRouter>
        <TopRisks risks={overview.topRisks} modules={overview.modules} />
      </MemoryRouter>,
    )
    expect(screen.getByRole('link').getAttribute('href')).toBe('/app/m/vulnintel/vulnerabilities')
    expect(screen.getByText('Critical')).toBeTruthy()
  })

  it('says when nothing is urgent', () => {
    render(
      <MemoryRouter>
        <TopRisks risks={[]} modules={[]} />
      </MemoryRouter>,
    )
    expect(screen.getByText('Nothing urgent')).toBeTruthy()
  })

  it('shows a module grade and counts, and "Soon" for modules not built yet', () => {
    render(
      <MemoryRouter>
        <ModulePostureCard module={module} />
      </MemoryRouter>,
    )
    const card = screen.getByRole('link')
    expect(card.getAttribute('href')).toBe('/app/m/vulnintel/vulnerabilities')
    expect(screen.getByTitle('Grade D · 64/100 (Weak)')).toBeTruthy()
    expect(screen.getByRole('img').getAttribute('aria-label')).toBe('Rating 64 out of 100 (Weak)')
    fireEvent.mouseEnter(card) // swings the needle again; the value stays the score
    expect(screen.getByRole('img').textContent).toContain('64')
    cleanup()

    render(
      <MemoryRouter>
        <ModulePostureCard module={{ ...module, status: 'ComingSoon', rating: null }} />
      </MemoryRouter>,
    )
    expect(screen.getByText('Soon')).toBeTruthy()
    expect(screen.queryByText('Critical')).toBeNull()
  })
})
