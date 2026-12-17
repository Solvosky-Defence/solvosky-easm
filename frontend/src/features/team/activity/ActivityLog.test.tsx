import { act, cleanup, fireEvent, render, screen, within } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { ActivityLog } from './ActivityLog'
import type { ActivityParams } from './api'
import { toDay } from './date-range'

const state = vi.hoisted(() => ({ params: [] as ActivityParams[] }))

vi.mock('./api', async (original) => ({
  ...(await original<typeof import('./api')>()),
  useActivityOptions: () => ({
    data: {
      actors: [
        { id: 'u1', name: 'Asha', role: 'Analyst' },
        { id: 'u2', name: 'Ravi', role: 'Org Admin' },
      ],
      categories: ['auth', 'finding', 'page'],
      resources: ['finding', 'page'],
    },
  }),
  useActivity: (params: ActivityParams) => {
    state.params.push(params)
    return {
      data: {
        items: [
          {
            id: 'a1',
            occurredAt: '2026-12-17T05:00:00Z',
            action: 'page.viewed',
            category: 'page',
            summary: 'Findings · /app/findings',
            actorId: 'u1',
            actorName: 'Asha',
            actorRole: 'Analyst',
            targetType: 'page',
            ipAddress: '203.0.113.9',
          },
          {
            id: 'a2',
            occurredAt: '2026-12-16T05:00:00Z',
            action: 'user.updated',
            category: 'user',
            summary: '<b>renamed</b>',
            actorName: 'SolvoSky support',
            actorRole: 'SolvoSky support',
            targetType: 'user',
            ipAddress: null,
          },
        ],
        totalCount: 2,
      },
      isLoading: false,
      isFetching: false,
      error: null,
      refetch: vi.fn(),
    }
  },
}))

afterEach(() => {
  cleanup()
  state.params.length = 0
  vi.useRealTimers()
})

describe('ActivityLog', () => {
  it('shows time, actor and role, action badge, resource, details as text and the IP address', () => {
    render(<ActivityLog scope="admins" canExport={false} />)

    for (const header of ['Time', 'Actor', 'Action', 'Resource', 'Details', 'IP address']) {
      expect(screen.getAllByText(header).length).toBeGreaterThan(0)
    }
    expect(screen.getByText('Page viewed')).toBeTruthy()
    expect(screen.getByText('Findings · /app/findings')).toBeTruthy()
    expect(screen.getByText('203.0.113.9')).toBeTruthy()
    expect(screen.getAllByText('SolvoSky support').length).toBe(2)
    expect(screen.getByText('<b>renamed</b>')).toBeTruthy() // never rendered as markup
    expect(screen.queryByRole('button', { name: /^Export/ })).toBeNull()
  })

  it('sends people, action type, resource and dates to the API, back on page 1', () => {
    render(<ActivityLog scope="admins" canExport />)
    fireEvent.click(screen.getByRole('button', { name: /^Export/ }))
    expect(
      within(screen.getByRole('menu', { name: 'Export format' }))
        .getAllByRole('menuitem')
        .map((m) => m.textContent),
    ).toEqual(['Export CSVSpreadsheet (Excel, Sheets)', 'Export PDFReport to share or print'])

    fireEvent.click(screen.getByRole('button', { name: 'People: Everyone' }))
    fireEvent.click(within(screen.getByRole('listbox')).getByRole('button', { name: /Ravi/ }))
    fireEvent.change(screen.getByLabelText('Action type'), { target: { value: 'finding' } })
    fireEvent.change(screen.getByLabelText('Resource type'), { target: { value: 'finding' } })
    fireEvent.click(screen.getByRole('button', { name: 'Date range: Any date' }))
    fireEvent.click(screen.getByRole('button', { name: 'Today' }))
    const today = toDay(new Date())

    expect(state.params.at(-1)).toMatchObject({
      scope: 'admins',
      page: 1,
      actor: ['u2'],
      category: 'finding',
      resource: 'finding',
      from: today,
      to: today,
    })
    expect(screen.getByRole('button', { name: /^Date range: \d/ })).toBeTruthy()

    fireEvent.click(screen.getByRole('button', { name: 'Clear filters' }))
    expect(state.params.at(-1)).toMatchObject({ actor: [], category: undefined, from: undefined })
  })

  it('searches once the user stops typing', () => {
    vi.useFakeTimers()
    render(<ActivityLog scope="admins" canExport={false} />)

    fireEvent.change(screen.getByPlaceholderText(/Search actor/), {
      target: { value: ' findings ' },
    })
    expect(state.params.at(-1)?.search).toBeUndefined()
    act(() => vi.advanceTimersByTime(300))
    expect(state.params.at(-1)?.search).toBe('findings')
  })

  it('offers Analysts only on User Activity, and admins only on Admin Activity', () => {
    render(<ActivityLog scope="users" canExport={false} />)
    fireEvent.click(screen.getByRole('button', { name: 'People: Everyone' }))
    let names = within(screen.getByRole('listbox'))
      .getAllByRole('option')
      .map((o) => o.textContent)
    expect(names).toEqual(['AshaAnalyst'])
    expect(state.params.at(-1)).toMatchObject({ scope: 'users' })

    cleanup()
    render(<ActivityLog scope="admins" canExport={false} />)
    fireEvent.click(screen.getByRole('button', { name: 'People: Everyone' }))
    names = within(screen.getByRole('listbox'))
      .getAllByRole('option')
      .map((o) => o.textContent)
    expect(names).toEqual(['RaviOrg Admin'])
  })
})
