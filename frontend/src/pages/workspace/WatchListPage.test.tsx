import { cleanup, fireEvent, render, screen, within } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { ListParams } from '../../features/admin/api'
import type { WatchListItem } from '../../features/workspace/api'
import { WatchListPage } from './WatchListPage'

const state = vi.hoisted(() => ({
  permissions: ['watchlist.view', 'reports.generate'] as string[],
  params: [] as ListParams[],
  navigate: vi.fn(),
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
})

function renderPage() {
  render(
    <MemoryRouter>
      <WatchListPage />
    </MemoryRouter>,
  )
}

describe('WatchListPage', () => {
  it('shows the organisation and a tab per identifier kind, with only the table below', () => {
    renderPage()

    expect(screen.getByText('Operations · MEGA · mega.io')).toBeTruthy()
    // The summary cards and charts were removed: the Watchlist is the table only.
    expect(screen.queryByRole('region', { name: 'AssetScope summary' })).toBeNull()
    expect(screen.queryByRole('region', { name: 'Attack surface insights' })).toBeNull()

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

  it('shows the alerts on each asset', () => {
    renderPage()
    expect(screen.getAllByTitle('1 Critical').length).toBeGreaterThan(0)
    expect(screen.getAllByTitle('2 Low').length).toBeGreaterThan(0)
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

  it('shows search, columns and filters in the header row next to Export', () => {
    renderPage()
    const header = within(screen.getByRole('group', { name: 'Search and filters' }))
    expect(header.getByPlaceholderText('Search records…')).toBeTruthy()
    expect(header.getByRole('button', { name: 'Visible columns' })).toBeTruthy()
    expect(header.getByRole('button', { name: 'Filters' })).toBeTruthy()
    expect(screen.getAllByPlaceholderText('Search records…')).toHaveLength(1)
  })
})
