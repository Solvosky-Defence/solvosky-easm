import { cleanup, fireEvent, render, screen, within } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { AdminTable } from './AdminTable'
import type { AdminColumn } from './AdminTable'
import type { TableState } from './use-table-state'

interface Row {
  id: string
  name: string
  status: string
}

const columns: AdminColumn<Row>[] = [
  { key: 'name', header: 'Organization', hideable: false, render: (r) => r.name },
  { key: 'status', header: 'Status', render: (r) => r.status },
]

const many: Row[] = Array.from({ length: 30 }, (_, i) => ({
  id: String(i + 1),
  name: `Org ${i + 1}`,
  status: i % 2 ? 'Trial' : 'Active',
}))

function bodyRows() {
  return within(document.querySelector('tbody')!).queryAllByRole('row')
}

function fakeTable(overrides: Partial<TableState> = {}): TableState {
  return {
    page: 1,
    pageSize: 25,
    search: '',
    filters: {},
    setPage: vi.fn(),
    setPageSize: vi.fn(),
    setSearch: vi.fn(),
    setFilter: vi.fn(),
    clearFilters: vi.fn(),
    params: {},
    ...overrides,
  }
}

describe('AdminTable – client mode', () => {
  afterEach(() => cleanup())

  it('pages the rows it is given and numbers them', () => {
    render(<AdminTable rows={many} columns={columns} rowKey={(r) => r.id} serial />)

    expect(bodyRows()).toHaveLength(25)
    expect(screen.getByText('Page 1 of 2 · Total 30 entries')).toBeTruthy()

    fireEvent.click(screen.getByRole('button', { name: 'Next page' }))
    expect(bodyRows()).toHaveLength(5)
    expect(screen.getByText('Page 2 of 2 · Total 30 entries')).toBeTruthy()
    expect(within(bodyRows()[0]!).getByText('26')).toBeTruthy() // Sr no continues across pages
    expect((screen.getByRole('button', { name: 'Next page' }) as HTMLButtonElement).disabled).toBe(
      true,
    )
  })

  it('searches with the given text and shows a no-match message', () => {
    render(
      <AdminTable rows={many} columns={columns} rowKey={(r) => r.id} searchText={(r) => r.name} />,
    )

    fireEvent.change(screen.getByRole('searchbox'), { target: { value: 'org 1' } })
    expect(bodyRows()).toHaveLength(11) // Org 1, Org 10–19

    fireEvent.change(screen.getByRole('searchbox'), { target: { value: 'nothing' } })
    expect(screen.getByText('No matching records')).toBeTruthy()
  })

  it('filters rows and clears filters', () => {
    render(
      <AdminTable
        rows={many}
        columns={columns}
        rowKey={(r) => r.id}
        filters={[
          { key: 'status', label: 'Status', options: ['Active', 'Trial'], value: (r) => r.status },
        ]}
      />,
    )

    fireEvent.click(screen.getByRole('button', { name: 'Filters' }))
    fireEvent.change(screen.getByRole('combobox', { name: /^Status/ }), {
      target: { value: 'Trial' },
    })
    expect(screen.getByText('Page 1 of 1 · Total 15 entries')).toBeTruthy()

    fireEvent.click(screen.getByRole('button', { name: 'Clear filters' }))
    expect(screen.getByText('Page 1 of 2 · Total 30 entries')).toBeTruthy()
  })

  it('hides optional columns but never identity columns', () => {
    render(<AdminTable rows={many.slice(0, 2)} columns={columns} rowKey={(r) => r.id} />)

    fireEvent.click(screen.getByRole('button', { name: 'Visible columns' }))
    expect(screen.queryByRole('checkbox', { name: 'Organization' })).toBeNull()
    fireEvent.click(screen.getByRole('checkbox', { name: 'Status' }))

    expect(screen.queryByRole('columnheader', { name: 'Status' })).toBeNull()
    expect(screen.getByRole('columnheader', { name: 'Organization' })).toBeTruthy()
  })

  it('renders untrusted values as text, never as HTML', () => {
    const rows = [
      { id: 'x', name: '<img src=x onerror=alert(1)>', status: '<script>alert(1)</script>' },
    ]
    render(<AdminTable rows={rows} columns={columns} rowKey={(r) => r.id} />)

    expect(screen.getByText('<script>alert(1)</script>')).toBeTruthy()
    expect(document.querySelector('tbody script, tbody img')).toBeNull()
  })

  it('shows the empty state when there are no rows', () => {
    render(
      <AdminTable
        rows={[]}
        columns={columns}
        rowKey={(r) => r.id}
        emptyTitle="No organizations yet"
      />,
    )

    expect(screen.getByText('No organizations yet')).toBeTruthy()
    expect(screen.getByText('Page 1 of 1 · Total 0 entries')).toBeTruthy()
  })
})

describe('AdminTable – server mode', () => {
  afterEach(() => cleanup())

  it('shows the page from the API as given and the API total', () => {
    render(
      <AdminTable
        rows={many.slice(0, 25)}
        total={1234}
        table={fakeTable()}
        columns={columns}
        rowKey={(r) => r.id}
      />,
    )

    expect(bodyRows()).toHaveLength(25)
    expect(screen.getByText('Page 1 of 50 · Total 1,234 entries')).toBeTruthy()
  })

  it('hands paging, search and filters to the table state instead of filtering locally', () => {
    const table = fakeTable()
    render(
      <AdminTable
        rows={many.slice(0, 25)}
        total={60}
        table={table}
        columns={columns}
        rowKey={(r) => r.id}
        searchText={(r) => r.name}
        filters={[{ key: 'status', label: 'Status', options: ['Active'] }]}
      />,
    )

    fireEvent.click(screen.getByRole('button', { name: 'Next page' }))
    expect(table.setPage).toHaveBeenCalledWith(2)

    fireEvent.change(screen.getByRole('searchbox'), { target: { value: 'zzz' } })
    expect(table.setSearch).toHaveBeenCalledWith('zzz')
    expect(bodyRows()).toHaveLength(25) // still the rows from the API

    fireEvent.click(screen.getByRole('button', { name: 'Filters' }))
    fireEvent.change(screen.getByRole('combobox', { name: /^Status/ }), {
      target: { value: 'Active' },
    })
    expect(table.setFilter).toHaveBeenCalledWith('status', 'Active')

    fireEvent.change(screen.getByRole('combobox', { name: /show/i }), { target: { value: '100' } })
    expect(table.setPageSize).toHaveBeenCalledWith(100)
  })

  it('shows an error with retry when the first load fails', () => {
    const onRetry = vi.fn()
    render(
      <AdminTable
        rows={undefined}
        table={fakeTable()}
        total={0}
        error={new Error('boom')}
        onRetry={onRetry}
        columns={columns}
        rowKey={(r) => r.id}
      />,
    )

    fireEvent.click(screen.getByRole('button', { name: /try again|retry/i }))
    expect(onRetry).toHaveBeenCalled()
  })
})
