import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import type { ReactNode } from 'react'
import { afterEach, describe, expect, it } from 'vitest'
import { ExpiringSoon } from './ExpiringSoon'
import { ExposedAssets } from './ExposedAssets'
import { FindingsAge } from './FindingsAge'
import { pageLink } from './insights-api'
import type { ChangeDay } from './insights-api'
import { RecentChanges } from './RecentChanges'

afterEach(cleanup)

const inRouter = (node: ReactNode) => render(<MemoryRouter>{node}</MemoryRouter>)
const none = { critical: 0, high: 0, medium: 0, low: 0, total: 0 }
const day = (date: string, critical: number, fixed: number): ChangeDay => ({
  day: date,
  found: { ...none, critical, total: critical },
  fixed,
})

describe('overview insights', () => {
  it('builds safe module links', () => {
    expect(pageLink('surfacewatch', 'certpulse')).toBe('/app/m/surfacewatch/certpulse')
    expect(pageLink('a/b', 'c')).toBe('/app/m/a%2Fb/c')
  })

  it('shows renewals on a status ring and time-left bars linking to their page', () => {
    inRouter(
      <ExpiringSoon
        items={[
          {
            kind: 'Certificate',
            name: 'old.bank.in',
            expiresOn: '2026-12-10',
            daysLeft: -2,
            urgency: 'Expired',
            moduleCode: 'surfacewatch',
            subModuleCode: 'certpulse',
          },
          {
            kind: 'Domain',
            name: 'bank.in',
            expiresOn: '2027-01-20',
            daysLeft: 39,
            urgency: 'Healthy',
            moduleCode: 'assetscope',
            subModuleCode: 'whois-watchguard',
          },
        ]}
      />,
    )
    expect(screen.getByRole('img', { name: 'old.bank.in: expired 2 days ago' })).toBeTruthy()
    expect(screen.getByRole('img', { name: 'bank.in: 39 days left' })).toBeTruthy()
    expect(screen.getAllByRole('link')[1]!.getAttribute('href')).toBe(
      '/app/m/assetscope/whois-watchguard',
    )
  })

  it('says when nothing needs renewing', () => {
    inRouter(<ExpiringSoon items={[]} />)
    expect(screen.getByText('Nothing to renew')).toBeTruthy()
  })

  it('charts the week’s changes and lists the latest', () => {
    inRouter(
      <RecentChanges
        days={[day('2026-12-11', 2, 0), day('2026-12-12', 1, 3)]}
        changes={[
          {
            findingId: '1',
            reference: 'SW-OP-1',
            title: '103.1.1.1:3306/tcp MySQL',
            severity: 'Critical',
            fixed: false,
            at: new Date().toISOString(),
            moduleCode: 'surfacewatch',
            subModuleCode: 'open-ports',
            subModuleName: 'Open Ports',
            asset: '103.1.1.1',
          },
        ]}
      />,
    )
    expect(screen.getByRole('img', { name: 'Last 7 days: 3 found, 3 fixed' })).toBeTruthy()
    expect(screen.getByText('New · Critical')).toBeTruthy()
    expect(screen.getByRole('link').getAttribute('href')).toBe('/app/m/surfacewatch/open-ports')
  })

  it('says when nothing changed this week', () => {
    inRouter(<RecentChanges days={[day('2026-12-12', 0, 0)]} changes={[]} />)
    expect(screen.getByText('No changes this week')).toBeTruthy()
  })

  it('charts the most exposed hosts with their counts', () => {
    inRouter(
      <ExposedAssets
        assets={[
          {
            asset: 'beta.bank.in',
            open: { critical: 3, high: 5, medium: 0, low: 1, total: 9 },
            worstModuleCode: 'vulnintel',
            worstSubModuleCode: 'library-scanner',
          },
        ]}
      />,
    )
    expect(screen.getByText('beta.bank.in')).toBeTruthy()
    expect(screen.getByText('3 critical · 9 open')).toBeTruthy()
    expect(screen.getByText('100%')).toBeTruthy()
    const [column] = screen.getAllByRole('link')
    expect(column!.getAttribute('href')).toBe('/app/m/vulnintel/library-scanner')
    fireEvent.mouseEnter(column!)
    expect(screen.getByRole('status').textContent).toContain('9 open')
  })

  it('shows findings age as progress rows and lists the oldest serious ones', () => {
    const { container } = inRouter(
      <FindingsAge
        bands={[
          { label: 'Under 7 days', count: 4 },
          { label: 'Over 90 days', count: 1 },
        ]}
        oldest={[
          {
            findingId: '9',
            reference: 'VI-CV-1',
            title: 'CVE-2021-41773',
            severity: 'Critical',
            daysOpen: 40,
            moduleCode: 'vulnintel',
            subModuleCode: 'vulnerabilities',
          },
        ]}
      />,
    )
    expect(
      screen.getByRole('img', { name: 'Findings age: Under 7 days 4, Over 90 days 1' }),
    ).toBeTruthy()
    fireEvent.mouseEnter(container.querySelector('[data-band="Over 90 days"]')!)
    expect(screen.getByText('20%')).toBeTruthy()
    expect(screen.getByText('1 over 30 days')).toBeTruthy()
    expect(screen.getByText('40d')).toBeTruthy()
  })
  it('counts findings over 30 days by band name, whatever order the bands come in', () => {
    inRouter(
      <FindingsAge
        bands={[
          { label: '30–90 days', count: 2 },
          { label: 'Under 7 days', count: 5 },
          { label: 'Over 90 days', count: 3 },
        ]}
        oldest={[]}
      />,
    )
    expect(screen.getByText('5 over 30 days')).toBeTruthy()
  })

  it('builds the chart from the changes when the per-day numbers are missing', () => {
    const { container } = inRouter(
      <RecentChanges
        days={[]}
        changes={[
          {
            findingId: 'f1',
            reference: 'SW-CP-1',
            asset: 'shop.example.com',
            title: 'Weak TLS',
            severity: 'High',
            moduleCode: 'surfacewatch',
            subModuleCode: 'certpulse',
            subModuleName: 'CertPulse',
            fixed: false,
            at: new Date().toISOString(),
          },
        ]}
      />,
    )
    expect(container.textContent).toContain('Weak TLS')
    expect(screen.getByRole('img', { name: 'Last 7 days: 1 found, 0 fixed' })).toBeTruthy()
  })
})
