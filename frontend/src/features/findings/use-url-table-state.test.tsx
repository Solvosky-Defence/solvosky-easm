import { act, renderHook } from '@testing-library/react'
import type { ReactNode } from 'react'
import { MemoryRouter, useLocation } from 'react-router'
import { describe, expect, it } from 'vitest'
import { useUrlTableState } from './use-url-table-state'

function setup(url: string) {
  const wrapper = ({ children }: { children: ReactNode }) => (
    <MemoryRouter initialEntries={[url]}>{children}</MemoryRouter>
  )
  return renderHook(
    () => ({
      table: useUrlTableState(['severity', 'module', 'subModule']),
      location: useLocation(),
    }),
    { wrapper },
  )
}

describe('useUrlTableState', () => {
  it('reads page, size, search and only the known filters from the URL', () => {
    const { result } = setup('/app/findings?severity=High&page=3&pageSize=50&search=rdp&bogus=1')

    expect(result.current.table.filters).toEqual({ severity: 'High' })
    expect(result.current.table.params).toEqual({
      severity: 'High',
      page: 3,
      pageSize: 50,
      search: 'rdp',
    })
  })

  it('ignores page sizes the table does not offer', () => {
    const { result } = setup('/app/findings?pageSize=5000&page=-2')
    expect(result.current.table.pageSize).toBe(25)
    expect(result.current.table.page).toBe(1)
  })

  it('writes filters to the URL, back to page 1, and changes several at once', () => {
    const { result } = setup('/app/findings?page=4&subModule=open-ports')

    act(() => result.current.table.setFilter('severity', 'Critical'))
    expect(result.current.location.search).toBe('?subModule=open-ports&severity=Critical')

    act(() => result.current.table.setFilters({ module: 'assetscope', subModule: '' }))
    expect(result.current.table.filters).toEqual({ severity: 'Critical', module: 'assetscope' })

    act(() => result.current.table.setPage(2))
    expect(result.current.table.page).toBe(2)

    act(() => result.current.table.clearFilters())
    expect(result.current.location.search).toBe('')
  })
})
