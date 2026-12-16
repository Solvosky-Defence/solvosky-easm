import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { WatchListGraph } from './api'
import { AttackSurfaceMap } from './AttackSurfaceMap'

const state = vi.hoisted(() => ({ navigate: vi.fn() }))

const none = { critical: 0, high: 0, medium: 0, low: 0, total: 0 }

const graph: WatchListGraph = {
  identifiersTotal: 5,
  identifiers: [
    {
      id: 'b1',
      type: 'domain',
      value: 'bank.in',
      status: 'Verified',
      alerts: { critical: 1, high: 0, medium: 2, low: 0, total: 3 },
      subdomains: 2,
      addresses: 1,
      childrenTotal: 20,
      children: [
        {
          name: 'api.bank.in',
          kind: 'subdomain',
          state: 'Active',
          alerts: { critical: 1, high: 0, medium: 0, low: 0, total: 1 },
        },
        { name: '9.9.9.9', kind: 'ip', alerts: none },
      ],
    },
    {
      id: 's1',
      type: 'domain',
      value: 'shop.com',
      status: 'Verified',
      alerts: none,
      subdomains: 0,
      addresses: 0,
      childrenTotal: 0,
      children: [],
    },
  ],
}

vi.mock('./api', () => ({
  useWatchListGraph: () => ({ data: graph, isLoading: false, error: null, refetch: vi.fn() }),
}))

vi.mock('react-router', async (original) => ({
  ...(await original<typeof import('react-router')>()),
  useNavigate: () => state.navigate,
}))

afterEach(() => {
  cleanup()
  state.navigate.mockReset()
})

function renderMap() {
  render(
    <MemoryRouter>
      <AttackSurfaceMap />
    </MemoryRouter>,
  )
}

describe('AttackSurfaceMap', () => {
  it('lists the riskiest assets and fans out the first one', () => {
    renderMap()

    expect(screen.getByText(/2 of 5 assets, riskiest first/)).toBeTruthy()
    expect(screen.getByRole('button', { name: /bank\.in/, pressed: true })).toBeTruthy()
    expect(screen.getByRole('img', { name: 'bank.in: 20 found, 3 open alerts' })).toBeTruthy()
    expect(screen.getByText('api.bank.in')).toBeTruthy()
    expect(screen.getByText('1 C')).toBeTruthy()
    expect(screen.getByText('IP address')).toBeTruthy()
    expect(screen.getByText('+18 more – open the asset for the full list')).toBeTruthy()
  })

  it('switches the fan to another asset and opens the asset page from the hub', () => {
    renderMap()

    fireEvent.click(screen.getByRole('button', { name: /shop\.com/ }))
    expect(screen.getByText('Nothing found under this asset yet')).toBeTruthy()

    fireEvent.click(screen.getByRole('button', { name: 'Open shop.com' }))
    expect(state.navigate).toHaveBeenCalledWith('/app/ops/watch-list/s1')
  })

  it('shows a legend so colour is never the only signal', () => {
    renderMap()
    const legend = screen.getByRole('list', { name: 'Legend' })
    expect(legend.textContent).toContain('Critical')
    expect(legend.textContent).toContain('No open alerts')
  })
})
