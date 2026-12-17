import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { SpiderNode, SpiderRoot } from './api'
import { SpiderMap } from './SpiderMap'

const none = { critical: 0, high: 0, medium: 0, low: 0, total: 0 }
const navigate = vi.fn()

const asn: SpiderNode = {
  key: 'asn:19281',
  kind: 'asn',
  label: 'AS19281',
  detail: 'Quad9 · Zurich, Switzerland',
  alerts: none,
  childrenTotal: 0,
  children: [],
}
const ip: SpiderNode = {
  key: 'ip:9.9.9.9',
  kind: 'ip',
  label: '9.9.9.9',
  detail: 'Switzerland',
  alerts: { critical: 1, high: 0, medium: 0, low: 0, total: 1 },
  childrenTotal: 1,
  children: [asn],
}
const branch: SpiderNode = {
  key: 'id-1',
  kind: 'identifier',
  label: 'bank.in',
  detail: 'domain',
  alerts: { critical: 1, high: 0, medium: 0, low: 2, total: 3 },
  childrenTotal: 2,
  children: [
    {
      key: 'host:bank.in',
      kind: 'domain',
      label: 'bank.in',
      detail: 'Main domain',
      alerts: none,
      childrenTotal: 1,
      children: [ip],
    },
    {
      key: 'host:www.bank.in',
      kind: 'subdomain',
      label: 'www.bank.in',
      detail: null,
      alerts: { critical: 0, high: 0, medium: 0, low: 2, total: 2 },
      childrenTotal: 0,
      children: [],
    },
  ],
}
const root: SpiderRoot = {
  organization: 'Bank of Test',
  alerts: { critical: 1, high: 0, medium: 0, low: 2, total: 3 },
  identifiers: [
    { ...branch, children: [] },
    {
      key: 'id-2',
      kind: 'identifier',
      label: 'bank',
      detail: 'keyword',
      alerts: none,
      childrenTotal: 0,
      children: [],
    },
  ],
}

const state: { loading: boolean } = { loading: false }

vi.mock('./api', () => ({
  useSpiderRoot: () => ({ data: root, isLoading: false, error: null, refetch: vi.fn() }),
  useSpiderBranch: (id: string | undefined) =>
    id && !state.loading
      ? { data: branch, error: null, refetch: vi.fn() }
      : { data: undefined, error: null, refetch: vi.fn() },
}))

vi.mock('react-router', async (original) => ({
  ...(await original<typeof import('react-router')>()),
  useNavigate: () => navigate,
}))

const button = (name: RegExp) => screen.getByRole('button', { name })

function renderMap() {
  render(
    <MemoryRouter>
      <SpiderMap />
    </MemoryRouter>,
  )
}

describe('SpiderMap', () => {
  afterEach(() => {
    cleanup()
    navigate.mockReset()
    state.loading = false
    window.localStorage.clear()
  })

  it('shows only identifiers and hosts with critical or high alerts when asked', () => {
    renderMap()
    fireEvent.click(screen.getByRole('button', { name: 'Critical & High only' }))
    expect(screen.queryByRole('button', { name: /^bank\. Keyword/ })).toBeNull()

    fireEvent.click(button(/^bank\.in\. Domain/))
    expect(screen.queryByRole('button', { name: /^www\.bank\.in/ })).toBeNull() // low alerts only
  })

  it('zooms the map and offers export only to users who may create reports', () => {
    renderMap()
    expect(screen.queryByRole('button', { name: /^Export/ })).toBeNull()
    fireEvent.click(screen.getByRole('button', { name: 'Zoom in' }))
    expect(screen.getByRole('toolbar', { name: 'Map view' }).textContent).toContain('125%')
    cleanup()

    render(
      <MemoryRouter>
        <SpiderMap canExport />
      </MemoryRouter>,
    )
    fireEvent.click(screen.getByRole('button', { name: /^Export/ }))
    expect(screen.getByRole('menuitem', { name: /Export PNG/ })).toBeTruthy()
    expect(screen.getByRole('menuitem', { name: /Export PDF/ })).toBeTruthy()
  })

  it('puts search and export in the page header row when given one', () => {
    const host = document.createElement('div')
    document.body.append(host)
    render(
      <MemoryRouter>
        <SpiderMap canExport headerTarget={host} />
      </MemoryRouter>,
    )
    expect(host.querySelector('input[type="search"]')).toBeTruthy()
    expect(host.textContent).toContain('Export')
    expect(screen.getAllByLabelText('Search identifiers')).toHaveLength(1)
    host.remove()
  })

  it('tells the user what the spider is watching', () => {
    renderMap()
    expect(screen.getByTestId('spider-status').textContent).toContain('Watching 2 assets')
  })

  it('turns the background animation off and remembers it', () => {
    renderMap()
    const toggle = screen.getByRole('button', { name: 'Background animation' })
    expect(toggle.getAttribute('aria-pressed')).toBe('true')
    expect(document.querySelectorAll('animateMotion')).toHaveLength(1)

    fireEvent.click(toggle)
    expect(toggle.getAttribute('aria-pressed')).toBe('false')
    expect(document.querySelectorAll('animateMotion')).toHaveLength(0)
    cleanup()

    renderMap()
    expect(
      screen.getByRole('button', { name: 'Background animation' }).getAttribute('aria-pressed'),
    ).toBe('false')
  })

  it('shows only the identifiers first, then drills down to hosts, IPs and the network', () => {
    renderMap()
    expect(button(/^bank\.in\. Domain/)).toBeTruthy()
    expect(button(/^bank\. Keyword/)).toBeTruthy()
    expect(screen.queryByRole('button', { name: /^www\.bank\.in/ })).toBeNull()

    fireEvent.click(button(/^bank\.in\. Domain/))
    expect(button(/^bank\.in\. Domain/).getAttribute('aria-expanded')).toBe('true')
    expect(button(/^www\.bank\.in\./)).toBeTruthy()
    expect(screen.queryByRole('button', { name: /^9\.9\.9\.9/ })).toBeNull()

    fireEvent.click(button(/^bank\.in\. Main domain/))
    fireEvent.click(button(/^9\.9\.9\.9\./))
    fireEvent.click(button(/^AS19281\./))

    const details = screen.getByRole('status')
    expect(details.textContent).toContain('Network')
    expect(details.textContent).toContain('AS19281')
    expect(details.textContent).toContain('Quad9 · Zurich, Switzerland')
  })

  it('closes everything below a step of the trail, or everything from the hub', () => {
    renderMap()
    fireEvent.click(button(/^bank\.in\. Domain/))
    fireEvent.click(button(/^bank\.in\. Main domain/))
    expect(button(/^9\.9\.9\.9\./)).toBeTruthy()

    fireEvent.click(screen.getByRole('button', { name: 'bank.in' })) // trail step
    expect(screen.queryByRole('button', { name: /^9\.9\.9\.9/ })).toBeNull()
    expect(button(/^www\.bank\.in\./)).toBeTruthy()

    fireEvent.click(button(/^Bank of Test: 2 identifiers/))
    expect(screen.queryByRole('button', { name: /^www\.bank\.in/ })).toBeNull()
  })

  it('opens the asset page of the opened identifier', () => {
    renderMap()
    fireEvent.click(button(/^bank\. Keyword/))
    fireEvent.click(screen.getByRole('button', { name: 'Open asset page' }))
    expect(navigate).toHaveBeenCalledWith('/app/ops/watch-list/id-2')
  })

  it('shows loading cards while a branch loads, and filters identifiers by search', () => {
    state.loading = true
    renderMap()
    fireEvent.click(button(/^bank\.in\. Domain/))
    expect(screen.getByRole('status', { name: 'Loading what was found' })).toBeTruthy()

    fireEvent.change(screen.getByLabelText('Search identifiers'), { target: { value: 'keyword' } })
    expect(screen.queryByRole('button', { name: /^bank\.in\. Domain/ })).toBeNull()
    expect(button(/^bank\. Keyword/)).toBeTruthy()
  })
})
