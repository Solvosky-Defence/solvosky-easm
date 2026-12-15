import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { ListParams, SubscriptionEvent } from '../api'
import { SubscriptionHistory } from './SubscriptionHistory'

const calls: ListParams[] = []
const entry: SubscriptionEvent = {
  id: 'e1',
  occurredAt: '2026-06-10T05:00:00Z',
  action: 'ModulesChanged',
  plan: 'Professional',
  modules: ['assetscope', 'mailshield'],
  term: 'OneYear',
  startsOn: '2026-01-01',
  endsOn: '2026-12-31',
  amount: 50000,
  status: 'Active',
  allowances: { orgAdmins: 1, analysts: 10, identifiers: 20 },
  changedBy: 'Ravi Shah',
  changes: ['Modules added: Mail Defense', 'Analyst seats 5 → 10'],
}

vi.mock('../api', async (original) => ({
  ...(await original<typeof import('../api')>()),
  useSubscriptionHistory: (_id: string, params: ListParams) => {
    calls.push(params)
    return { data: [entry], isLoading: false, isFetching: false, error: null, refetch: vi.fn() }
  },
}))
vi.mock('./history-api', () => ({
  useSubscriptionOn: () => ({ data: undefined, isFetching: false, error: null }),
}))
vi.mock('../use-module-options', () => ({
  useModuleOptions: () => ({ options: [], isLoading: false, nameOf: (code: string) => code }),
}))

afterEach(() => {
  cleanup()
  calls.length = 0
})

describe('SubscriptionHistory', () => {
  it('shows what changed, who changed it, and the export buttons', () => {
    render(<SubscriptionHistory organizationId="o1" />)

    expect(screen.getByText('Modules added: Mail Defense')).toBeTruthy()
    expect(screen.getByText('Analyst seats 5 → 10')).toBeTruthy()
    expect(screen.getByText('Ravi Shah')).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Export CSV' })).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Export PDF' })).toBeTruthy()
    expect(screen.getByLabelText('Subscription date')).toBeTruthy()
  })

  it('asks the API for whole India days when a date range is chosen', () => {
    render(<SubscriptionHistory organizationId="o1" />)

    fireEvent.change(screen.getByLabelText('From date'), { target: { value: '2026-06-01' } })

    expect(calls.at(-1)).toEqual({ from: '2026-06-01T00:00:00+05:30', to: undefined })
  })
})
