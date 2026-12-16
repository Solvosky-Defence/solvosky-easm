import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { WatchListItem } from '../../../workspace/api'
import { FindingsTab } from '../FindingsTab'

const seen: { params: Record<string, unknown>[]; summaryFails: boolean } = {
  params: [],
  summaryFails: false,
}

vi.mock('../api', () => ({
  useAssetFindingSummary: () =>
    seen.summaryFails
      ? { data: undefined, error: new Error('404'), refetch: vi.fn() }
      : {
          data: {
            open: { critical: 2, high: 4, medium: 3, low: 0, total: 9 },
            resolved: 5,
            modules: [
              {
                code: 'vulnintel',
                name: 'Vulnerabilities',
                routeKey: 'vulnerabilities',
                iconKey: 'vulnintel',
                open: { critical: 2, high: 2, medium: 0, low: 0, total: 4 },
                resolved: 2,
              },
              {
                code: 'legacy',
                name: 'legacy',
                routeKey: null,
                iconKey: null,
                open: { critical: 0, high: 0, medium: 0, low: 0, total: 0 },
                resolved: 3,
              },
            ],
          },
        },
  useAssetFindings: (_id: string, params: Record<string, unknown>) => {
    seen.params.push(params)
    return {
      data: { items: [], page: 1, pageSize: 25, totalCount: 0 },
      isLoading: false,
      isFetching: false,
      error: null,
      refetch: vi.fn(),
    }
  },
}))

vi.mock('../../../catalog/api', () => ({ useModuleRegistry: () => ({ data: [] }) }))

const item = { id: 'id-1', type: 'domain', value: 'bank.in' } as WatchListItem
const lastParams = () => seen.params.at(-1)!

function renderTab() {
  render(
    <MemoryRouter>
      <FindingsTab item={item} />
    </MemoryRouter>,
  )
}

describe('Findings tab', () => {
  afterEach(() => {
    cleanup()
    seen.params = []
    seen.summaryFails = false
  })

  it('shows open findings per severity and per module, with links to the modules', () => {
    renderTab()
    expect(screen.getByRole('button', { name: /^Critical\s*2/ })).toBeTruthy()
    expect(screen.getByRole('button', { name: /^Low\s*0/ })).toBeTruthy()

    const table = screen.getByRole('region', { name: 'Findings by module' })
    expect(table.textContent).toContain('Vulnerabilities')
    expect(table.textContent).toContain('legacy')
    expect(screen.getByRole('link', { name: 'Open Vulnerabilities' }).getAttribute('href')).toBe(
      '/app/m/vulnerabilities',
    )
    expect(screen.queryByRole('link', { name: 'Open legacy' })).toBeNull() // not in the catalogue
  })

  it('filters the alert list by severity and by module, and back', () => {
    renderTab()
    fireEvent.click(screen.getByRole('button', { name: /^Critical\s*2/ }))
    expect(lastParams().severity).toBe('Critical')

    fireEvent.click(screen.getByRole('button', { name: /^Vulnerabilities/ }))
    expect(lastParams().module).toBe('vulnintel')
    expect(screen.getByText('Showing open findings of')).toBeTruthy()

    fireEvent.click(screen.getByRole('button', { name: 'Show all' }))
    expect(lastParams().module).toBeUndefined()
    fireEvent.click(screen.getByRole('button', { name: /^Critical\s*2/ }))
    expect(lastParams().severity).toBeUndefined()
  })

  it('says when the summary could not be loaded instead of showing empty numbers', () => {
    seen.summaryFails = true
    renderTab()
    expect(screen.getByRole('alert').textContent).toContain('could not be loaded')
    expect(screen.getByRole('button', { name: 'Try again' })).toBeTruthy()
    expect(screen.queryByText('No findings on this asset yet.')).toBeNull()
  })
})
