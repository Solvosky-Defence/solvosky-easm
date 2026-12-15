import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { WatchListItem } from '../workspace/api'
import { IdentifierDetails } from './IdentifierDetails'

const calls = vi.hoisted(() => ({ subdomains: [] as string[], addresses: [] as string[] }))

vi.mock('./api', () => ({
  useWatchListSubdomains: (id: string) => {
    calls.subdomains.push(id)
    return {
      data: {
        items: [
          {
            id: 's1',
            name: 'www.bank.in',
            state: 'Active',
            addresses: ['9.9.9.9'],
            wildcard: false,
            firstSeenAt: '2026-12-01T00:00:00Z',
            lastSeenAt: '2026-12-15T00:00:00Z',
          },
          {
            id: 's2',
            name: 'old.bank.in',
            state: 'Inactive',
            addresses: [],
            wildcard: false,
            firstSeenAt: '2026-11-01T00:00:00Z',
            lastSeenAt: '2026-11-20T00:00:00Z',
          },
        ],
        page: 1,
        pageSize: 10,
        totalCount: 2,
      },
      isLoading: false,
      isFetching: false,
      error: null,
      refetch: vi.fn(),
    }
  },
  useWatchListAddresses: (id: string) => {
    calls.addresses.push(id)
    return {
      data: {
        items: [
          {
            ip: '9.9.9.9',
            version: 'IPv4',
            hostCount: 12,
            hosts: ['www.bank.in', 'api.bank.in'],
            asn: 'AS19281',
            network: 'Quad9',
            country: 'Switzerland',
            city: 'Zurich',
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
    }
  },
}))

const item = (overrides: Partial<WatchListItem>): WatchListItem => ({
  id: 'i1',
  type: 'domain',
  typeName: 'Domain',
  value: 'bank.in',
  status: 'Verified',
  submittedAt: '2026-12-01T00:00:00Z',
  subdomains: 2,
  addresses: 1,
  ...overrides,
})

afterEach(() => {
  cleanup()
  calls.subdomains.length = 0
  calls.addresses.length = 0
})

describe('IdentifierDetails', () => {
  it('lists subdomains with their state, then IP addresses with hosts and network', () => {
    render(<IdentifierDetails item={item({})} />)

    expect(screen.getByRole('tab', { name: 'Subdomains (2)', selected: true })).toBeTruthy()
    expect(screen.getByText('www.bank.in')).toBeTruthy()
    expect(screen.getByText('Inactive')).toBeTruthy()
    expect(calls.subdomains).toContain('i1')

    fireEvent.click(screen.getByRole('tab', { name: 'IP addresses (1)' }))
    expect(screen.getByText('12 hosts')).toBeTruthy()
    expect(screen.getByText('www.bank.in, api.bank.in +10 more')).toBeTruthy()
    expect(screen.getByText('AS19281 · Quad9')).toBeTruthy()
    expect(screen.getByText('Zurich, Switzerland')).toBeTruthy()
  })

  it('shows only the address tab for an IP address identifier', () => {
    render(
      <IdentifierDetails item={item({ type: 'ip-address', value: '9.9.9.9', subdomains: null })} />,
    )

    expect(screen.getAllByRole('tab')).toHaveLength(1)
    expect(screen.getByRole('tab', { name: 'IP address', selected: true })).toBeTruthy()
    expect(calls.subdomains).toHaveLength(0)
  })

  it('explains pending identifiers instead of loading lists', () => {
    render(<IdentifierDetails item={item({ status: 'Pending' })} />)

    expect(screen.getByText(/waiting for verification/)).toBeTruthy()
    expect(screen.queryByRole('tab')).toBeNull()
    expect(calls.subdomains).toHaveLength(0)
  })
})
