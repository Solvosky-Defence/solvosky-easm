import { act, renderHook } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { useTableState } from './use-table-state'

describe('useTableState', () => {
  beforeEach(() => vi.useFakeTimers())
  afterEach(() => vi.useRealTimers())

  it('starts on page 1 with the fixed parameters', () => {
    const { result } = renderHook(() =>
      useTableState({ organizationId: 'org-1', sort: '-createdAt' }, 10),
    )

    expect(result.current.params).toEqual({
      organizationId: 'org-1',
      sort: '-createdAt',
      page: 1,
      pageSize: 10,
      search: undefined,
    })
  })

  it('debounces the search and sends it trimmed', () => {
    const { result } = renderHook(() => useTableState())

    act(() => result.current.setSearch('  acme '))
    expect(result.current.search).toBe('  acme ')
    expect(result.current.params.search).toBeUndefined() // not sent while typing

    act(() => vi.advanceTimersByTime(300))
    expect(result.current.params.search).toBe('acme')
  })

  it('goes back to page 1 when search, filters or page size change', () => {
    const { result } = renderHook(() => useTableState())

    act(() => result.current.setPage(4))
    expect(result.current.params.page).toBe(4)

    act(() => result.current.setFilter('status', 'Active'))
    expect(result.current.params).toMatchObject({ status: 'Active', page: 1 })

    act(() => result.current.setPage(3))
    act(() => result.current.setPageSize(50))
    expect(result.current.params).toMatchObject({ page: 1, pageSize: 50 })

    act(() => result.current.setPage(2))
    act(() => result.current.setSearch('x'))
    expect(result.current.page).toBe(1)
  })

  it('removes empty filters and clears all filters', () => {
    const { result } = renderHook(() => useTableState())

    act(() => result.current.setFilter('plan', 'Enterprise'))
    act(() => result.current.setFilter('status', 'Trial'))
    act(() => result.current.setFilter('plan', ''))
    expect(result.current.filters).toEqual({ status: 'Trial' })
    expect(result.current.params).not.toHaveProperty('plan')

    act(() => result.current.clearFilters())
    expect(result.current.filters).toEqual({})
  })

  it('keeps the same params object while nothing changes (no extra API calls)', () => {
    const { result, rerender } = renderHook(({ fixed }) => useTableState(fixed), {
      initialProps: { fixed: { organizationId: 'org-1' } },
    })
    const first = result.current.params

    rerender({ fixed: { organizationId: 'org-1' } }) // new object, same content
    expect(result.current.params).toBe(first)
  })
})
