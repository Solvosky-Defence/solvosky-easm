import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { MemoryRouter, Route, Routes } from 'react-router'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { AssetProfile } from '../../features/watchlist/profile/api'
import { WatchListAssetPage } from './WatchListAssetPage'

const ID = '0193a3a4-1111-7222-8333-944455556666'

const state = vi.hoisted(() => ({ profile: undefined as unknown }))

const domainProfile: AssetProfile = {
  identifier: {
    id: ID,
    type: 'domain',
    typeName: 'Domain',
    value: 'examplebank.com',
    status: 'Verified',
    submittedAt: '2026-12-10T05:00:00Z',
    reviewedAt: '2026-12-10T06:00:00Z',
    lastScannedAt: '2026-12-15T13:00:00Z',
    subdomains: 12,
    addresses: 6,
    openAlerts: { critical: 0, high: 1, medium: 11, low: 0, total: 12 },
  },
  host: {
    state: 'Active',
    addresses: ['203.0.113.10'],
    cnameChain: [],
    wildcard: false,
    httpsStatus: 200,
    probedAt: '2026-12-15T13:00:00Z',
  },
  whois: { registrar: 'Example Registrar', nameServers: ['ns1.example.net'] },
  dns: { a: ['203.0.113.10'], aaaa: [], cname: [], ns: ['ns1.example.net'] },
  webHosts: 8,
  scanHealth: {
    lastStatus: 'Succeeded',
    lastFinishedAt: '2026-12-15T13:00:00Z',
    scansLast30Days: 4,
  },
  alertsByCheck: [],
}

const binProfile: AssetProfile = {
  ...domainProfile,
  identifier: {
    ...domainProfile.identifier,
    type: 'bin-number',
    typeName: 'BIN Number',
    value: '45678901',
    subdomains: null,
    addresses: null,
  },
  host: null,
  whois: null,
}

const ipProfile: AssetProfile = {
  ...domainProfile,
  identifier: {
    ...domainProfile.identifier,
    type: 'ip-address',
    typeName: 'IP Address',
    value: '9.9.9.9',
  },
  location: { asn: 'AS19281', network: 'Quad9', country: 'Switzerland', city: 'Zurich' },
}

vi.mock('../../features/watchlist/profile/api', () => ({
  useAssetProfile: () => ({
    data: state.profile ?? domainProfile,
    isLoading: false,
    error: null,
    refetch: vi.fn(),
  }),
  useLinkedDomains: () => ({
    data: {
      items: [
        {
          name: 'dns.bank.in',
          rootDomain: 'bank.in',
          state: 'Active',
          firstSeenAt: '2026-12-01T00:00:00Z',
          lastSeenAt: '2026-12-15T00:00:00Z',
        },
      ],
      page: 1,
      pageSize: 10,
      totalCount: 1,
    },
    isLoading: false,
    isFetching: false,
    error: null,
    refetch: vi.fn(),
  }),
  useAssetFindings: () => ({
    data: { items: [], page: 1, pageSize: 25, totalCount: 0 },
    isLoading: false,
    isFetching: false,
    error: null,
    refetch: vi.fn(),
  }),
  useAssetTrends: () => ({
    data: {
      days: ['2026-12-15', '2026-12-16'],
      assets: [1, 1],
      verified: [1, 1],
      groups: {},
      subdomains: [10, 12],
      addresses: [6, 6],
      openAlerts: [10, 12],
      urgentAlerts: [1, 1],
      newSubdomains: [0, 2],
    },
  }),
  useAssetGraph: () => ({
    data: {
      id: '0193a3a4-1111-7222-8333-944455556666',
      type: 'domain',
      value: 'examplebank.com',
      status: 'Verified',
      alerts: { critical: 0, high: 1, medium: 11, low: 0, total: 12 },
      subdomains: 12,
      addresses: 6,
      childrenTotal: 1,
      children: [
        {
          name: 'api.examplebank.com',
          kind: 'subdomain',
          state: 'Active',
          alerts: { critical: 0, high: 1, medium: 0, low: 0, total: 1 },
        },
      ],
    },
  }),
  useAssetHistory: () => ({
    data: [
      {
        at: '2026-12-10T05:00:00Z',
        kind: 'added',
        text: 'examplebank.com added to AssetScope',
      },
    ],
    isLoading: false,
    error: null,
    refetch: vi.fn(),
  }),
}))

vi.mock('../../features/catalog/api', () => ({
  useModuleRegistry: () => ({
    data: [
      {
        code: 'surfacewatch',
        name: 'Surface Intelligence',
        iconKey: 's',
        routeKey: 'surfacewatch',
        status: 'Active',
        displayOrder: 1,
        subModules: [],
      },
      {
        code: 'darkweb',
        name: 'Dark Web & Leaks',
        iconKey: 'd',
        routeKey: 'darkweb',
        status: 'ComingSoon',
        displayOrder: 2,
        subModules: [],
      },
    ],
  }),
}))

vi.mock('../../features/watchlist/api', () => ({
  useWatchListSummary: () => ({
    data: {
      subdomains: 100,
      addresses: 50,
      openAlerts: { critical: 0, high: 1, medium: 20, low: 0, total: 21 },
    },
  }),
  useWatchListSubdomains: () => ({
    data: { items: [], page: 1, pageSize: 10, totalCount: 0 },
    isLoading: false,
    isFetching: false,
    error: null,
    refetch: vi.fn(),
  }),
  useWatchListAddresses: () => ({
    data: { items: [], page: 1, pageSize: 10, totalCount: 0 },
    isLoading: false,
    isFetching: false,
    error: null,
    refetch: vi.fn(),
  }),
}))

afterEach(() => {
  cleanup()
  state.profile = undefined
})

function renderAt(id: string) {
  render(
    <MemoryRouter initialEntries={[`/app/ops/watch-list/${id}`]}>
      <Routes>
        <Route path="/app/ops/watch-list/:id" element={<WatchListAssetPage />} />
      </Routes>
    </MemoryRouter>,
  )
}

describe('WatchListAssetPage', () => {
  it('shows the header, counts, asset information and monitoring summary', () => {
    renderAt(ID)

    expect(screen.getByRole('heading', { name: 'examplebank.com' })).toBeTruthy()
    expect(screen.getByText('Monitoring active')).toBeTruthy()
    expect(screen.getByText(/First added: 10 Dec 2026/)).toBeTruthy()
    expect(screen.getByRole('button', { name: /^Subdomains: 12\./ })).toBeTruthy()
    expect(screen.getByRole('button', { name: /^IP Addresses: 6\./ })).toBeTruthy()
    expect(screen.getByRole('button', { name: /^Live websites: 8\. 8 of 13 hosts/ })).toBeTruthy()
    expect(screen.getByRole('button', { name: /^Findings: 12\. 1 critical or high/ })).toBeTruthy()
    expect(screen.getByText('Asset map')).toBeTruthy()
    expect(screen.getByText('api.examplebank.com')).toBeTruthy()
    expect(screen.getByText('Example Registrar')).toBeTruthy()
    expect(screen.getByText('Reachable')).toBeTruthy()
    expect(screen.getByText('Successful')).toBeTruthy()
    expect(screen.getByRole('link', { name: /Back to AssetScope/ })).toBeTruthy()
  })

  it('switches tabs: DNS records, findings and history', () => {
    renderAt(ID)

    fireEvent.click(screen.getByRole('tab', { name: 'DNS Records' }))
    expect(screen.getByText('ns1.example.net')).toBeTruthy()

    fireEvent.click(screen.getByRole('tab', { name: 'Findings' }))
    expect(screen.getByText('Open security findings')).toBeTruthy()
    expect(screen.getByTitle('11 Medium')).toBeTruthy()

    fireEvent.click(screen.getByRole('tab', { name: 'History' }))
    expect(screen.getByText('examplebank.com added to AssetScope')).toBeTruthy()
  })

  it('refuses an address that is not an asset id', () => {
    renderAt('not-a-guid')
    expect(screen.queryByRole('heading', { name: 'examplebank.com' })).toBeNull()
  })

  it('shows IP tabs: network overview, linked domains and port checks', () => {
    state.profile = ipProfile
    renderAt(ID)

    expect(screen.getAllByRole('tab').map((t) => t.textContent)).toEqual([
      'Overview',
      'Linked Domains',
      'Open Ports',
      'Services',
      'Reputation',
      'Findings',
      'History',
    ])
    expect(screen.getByText('AS19281 · Quad9')).toBeTruthy()
    expect(screen.getByText('Zurich, Switzerland')).toBeTruthy()

    fireEvent.click(screen.getByRole('tab', { name: 'Linked Domains' }))
    expect(screen.getByText('dns.bank.in')).toBeTruthy()

    fireEvent.click(screen.getByRole('tab', { name: 'Open Ports' }))
    expect(screen.getByText('Ports and protocols reachable from the internet.')).toBeTruthy()
    expect(screen.getByText('Nothing found by this check')).toBeTruthy()
  })

  it('shows BIN exposure monitoring as coming soon while Dark Web is not live', () => {
    state.profile = binProfile
    renderAt(ID)

    expect(screen.getByText('Visa')).toBeTruthy()
    expect(screen.getByText('Full card numbers and CVV are never stored or shown')).toBeTruthy()

    fireEvent.click(screen.getByRole('tab', { name: 'Exposure Monitoring' }))
    expect(screen.getByText('Coming soon')).toBeTruthy()
    expect(screen.getByText(/part of Dark Web & Leaks/)).toBeTruthy()
  })

  it('opens the matching tab when an overview card is clicked', () => {
    renderAt(ID)
    fireEvent.click(screen.getByRole('button', { name: /^Findings: 12\./ }))
    expect(screen.getByRole('tab', { name: 'Findings', selected: true })).toBeTruthy()
  })
})
