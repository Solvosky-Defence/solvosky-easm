import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { ListParams } from '../../features/admin/api'
import type { WatchListItem } from '../../features/workspace/api'
import { WatchListPage } from './WatchListPage'

const state = vi.hoisted(() => ({
  permissions: ['watchlist.view', 'reports.generate'] as string[],
  params: [] as ListParams[],
  navigate: vi.fn(),
  trendDays: [] as number[],
}))

vi.mock('react-router', async (original) => ({
  ...(await original<typeof import('react-router')>()),
  useNavigate: () => state.navigate,
}))

const row = (overrides: Partial<WatchListItem>): WatchListItem => ({
  openAlerts: { critical: 1, high: 0, medium: 0, low: 2, total: 3 },
  id: 'd1',
  type: 'domain',
  typeName: 'Domain',
  value: 'bank.in',
  status: 'Verified',
  submittedAt: '2025-06-10T05:00:00Z',
  reviewedAt: '2025-06-11T05:00:00Z',
  lastScannedAt: '2026-12-15T06:00:00Z',
  subdomains: 1234,
  addresses: 15,
  ...overrides,
})

const paged = <T,>(items: T[]) => ({
  data: { items, page: 1, pageSize: 25, totalCount: items.length },
  isLoading: false,
  isFetching: false,
  error: null,
  refetch: vi.fn(),
})

vi.mock('../../features/workspace/api', () => ({
  useMe: () => ({
    data: {
      permissions: state.permissions,
      modules: [],
      user: {},
      organization: { name: 'MEGA', rootDomain: 'mega.io' },
    },
  }),
}))

vi.mock('../../features/watchlist/kpi/api', async (original) => ({
  ...(await original<typeof import('../../features/watchlist/kpi/api')>()),
  useWatchListTrends: (days: number) => {
    state.trendDays.push(days)
    return {
      data: {
        days: ['2026-12-14', '2026-12-15', '2026-12-16'],
        assets: [18, 19, 20],
        verified: [16, 17, 18],
        groups: { domains: [1, 2, 2], 'ip-addresses': [3, 3, 3], subdomains: [4, 4, 4] },
        subdomains: [1200, 1220, 1234],
        addresses: [12, 14, 15],
        openAlerts: [6, 6, 7],
        urgentAlerts: [2, 3, 3],
        newSubdomains: [10, 20, 14],
      },
    }
  },
}))

vi.mock('../../features/watchlist/graph/api', () => ({
  useWatchListGraph: () => ({ data: { identifiers: [], identifiersTotal: 0 }, isLoading: false }),
}))

vi.mock('../../features/watchlist/api', () => ({
  WATCH_LIST_EXPORT_URL: '/watchlist/export',
  useWatchList: (params: ListParams) => {
    state.params.push(params)
    return paged([
      row({}),
      row({
        id: 'p1',
        value: 'new.in',
        status: 'Pending',
        subdomains: 0,
        addresses: 0,
        lastScannedAt: undefined,
      }),
    ])
  },
  useWatchListSummary: () => ({
    data: {
      identifiers: 20,
      verified: 18,
      pending: 2,
      rejected: 0,
      subdomains: 1234,
      newSubdomains: 4,
      inactiveSubdomains: 2,
      addresses: 15,
      groups: {
        domains: 2,
        'ip-addresses': 3,
        subdomains: 4,
        'app-urls': 2,
        'social-media': 2,
        'email-ids': 2,
        keywords: 2,
        bin: 3,
      },
      subdomainsListed: 4,
      lastScanAt: '2026-12-15T06:00:00Z',
      openAlerts: { critical: 1, high: 2, medium: 0, low: 4, total: 7 },
      discovery: [{ date: '2026-12-15', subdomains: 3 }],
      networks: [{ name: 'Cloudflare, Inc.', count: 3 }],
      countries: [{ name: 'India', count: 2 }],
    },
    isLoading: false,
  }),
  useWatchListSubdomains: () => paged([]),
  useFoundSubdomains: () =>
    paged([
      {
        name: 'www.bank.in',
        domain: 'bank.in',
        state: 'New',
        addresses: ['9.9.9.9'],
        firstSeenAt: '2026-12-15T06:00:00Z',
        lastSeenAt: '2026-12-15T06:00:00Z',
        addedAsIdentifier: false,
      },
    ]),
  useWatchListAddresses: () => paged([]),
}))

afterEach(() => {
  cleanup()
  state.permissions = ['watchlist.view', 'reports.generate']
  state.params.length = 0
  state.navigate.mockReset()
  state.trendDays.length = 0
})

function renderPage() {
  render(
    <MemoryRouter>
      <WatchListPage />
    </MemoryRouter>,
  )
}

describe('WatchListPage', () => {
  it('shows the organisation, the category cards and a tab per identifier kind', () => {
    renderPage()

    expect(screen.getByText('Operations · MEGA · mega.io')).toBeTruthy()
    expect(screen.getByRole('region', { name: 'AssetScope summary' })).toBeTruthy()
    expect(screen.getByRole('button', { name: /^Total assets: 20\. 18 active/ })).toBeTruthy()
    expect(screen.getByRole('button', { name: /^Domains & IPs: 9\./ })).toBeTruthy() // 2 + 3 + 4
    expect(screen.getByRole('button', { name: /^Brand & Social: 6\./ })).toBeTruthy() // 2 + 2 + 2
    expect(screen.getByRole('button', { name: /^Identity & BIN: 5\./ })).toBeTruthy() // 2 + 3
    expect(screen.getByText('+2 in 30 days')).toBeTruthy() // total assets 18 → 20

    const tabs = screen.getAllByRole('tab')
    expect(tabs.map((t) => t.textContent)).toEqual([
      'Domains2',
      'IP Addresses3',
      'Subdomains4',
      'App URLs2',
      'Social Media2',
      'Email IDs2',
      'Keywords2',
      'BIN3',
    ])
    expect(screen.getByRole('tab', { name: 'Domains (2)', selected: true })).toBeTruthy()
  })

  it('lists assets with monitor date and status, and has no add or delete actions', () => {
    renderPage()

    expect(screen.getByText('11 Jun 2025')).toBeTruthy()
    expect(screen.getByText('Active')).toBeTruthy()
    expect(screen.getByText('Pending')).toBeTruthy()
    expect(screen.getAllByText('1,234').length).toBeGreaterThan(0)
    expect(screen.queryByRole('button', { name: /add asset|delete|remove/i })).toBeNull()
    expect(screen.queryByText('Managed by SolvoSky support')).toBeNull()
    expect(screen.queryByText('Last scanned')).toBeNull()
  })

  it('asks the API for the chosen tab and hides the found columns for other kinds', () => {
    renderPage()
    expect(state.params.at(-1)).toMatchObject({ group: 'domains' })

    fireEvent.click(screen.getByRole('tab', { name: 'Keywords (2)' }))

    expect(state.params.at(-1)).toMatchObject({ group: 'keywords', page: 1 })
    expect(screen.queryByText('Subdomains found')).toBeNull()
  })

  it('opens the detail page of a domain with the eye icon', () => {
    renderPage()

    fireEvent.click(screen.getByRole('button', { name: 'View details of bank.in' }))

    expect(state.navigate).toHaveBeenCalledWith('/app/ops/watch-list/d1')
    expect(screen.queryByRole('region', { name: 'Details of bank.in' })).toBeNull()
  })

  it('offers the report export only with the reports permission', () => {
    renderPage()
    fireEvent.click(screen.getByRole('button', { name: 'Export Report' }))
    expect(screen.getByRole('button', { name: 'Export CSV' })).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Export PDF' })).toBeTruthy()
    expect(screen.getByLabelText('What to export')).toBeTruthy()

    cleanup()
    state.permissions = ['watchlist.view']
    renderPage()
    expect(screen.queryByRole('button', { name: 'Export Report' })).toBeNull()
  })

  it('shows exposure numbers, insight charts and the alerts on each asset', () => {
    renderPage()

    expect(screen.queryByText(/Real-time monitoring/)).toBeNull()
    expect(screen.queryByText('Watchlist Monitor')).toBeNull()
    expect(
      screen.getByRole('button', { name: /^Open alerts: 7\. 3 critical or high need attention/ }),
    ).toBeTruthy()
    expect(screen.getAllByText('90%').length).toBeGreaterThan(0) // 18 of 20 verified
    expect(screen.getByRole('region', { name: 'Attack surface insights' })).toBeTruthy()
    expect(screen.getByText('Cloudflare, Inc.')).toBeTruthy()
    fireEvent.click(screen.getByRole('radio', { name: 'countries' }))
    expect(screen.getByText('India')).toBeTruthy()
    expect(screen.getAllByTitle('1 Critical').length).toBeGreaterThan(0)
    expect(screen.getByText('No open alerts')).toBeTruthy()
  })

  it('lists every subdomain found on the Subdomains tab with its main domain', () => {
    renderPage()

    fireEvent.click(screen.getByRole('tab', { name: 'Subdomains (4)' }))

    expect(screen.getByText('www.bank.in')).toBeTruthy()
    expect(screen.getByText('Under bank.in')).toBeTruthy()
    expect(screen.getByText('9.9.9.9')).toBeTruthy()
    expect(screen.queryByRole('button', { name: /details of/ })).toBeNull()
  })

  it('uses an icon-only button with a clear label for the details', () => {
    renderPage()
    const button = screen.getByRole('button', { name: 'View details of bank.in' })
    expect(button.textContent).toBe('')
    expect(button.getAttribute('title')).toBe('View details')
  })

  it('opens the matching tab when a summary card is clicked', () => {
    renderPage()

    fireEvent.click(screen.getByRole('button', { name: /^Subdomains found:/ }))
    expect(screen.getByRole('tab', { name: 'Subdomains (4)', selected: true })).toBeTruthy()
    expect(screen.getByText('Under bank.in')).toBeTruthy()

    fireEvent.click(screen.getByRole('button', { name: /^Public IP addresses:/ }))
    expect(state.params.at(-1)).toMatchObject({ group: 'ip-addresses' })
  })

  it('changes the trend range of the cards', () => {
    renderPage()
    expect(state.trendDays.at(-1)).toBe(30)

    fireEvent.click(screen.getByRole('radio', { name: '7D' }))

    expect(state.trendDays.at(-1)).toBe(7)
    expect(screen.getByText('+2 in 7 days')).toBeTruthy()
  })
})
