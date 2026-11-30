import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { DataTable } from './DataTable'
import type { Column, DataTableProps } from './DataTable'

interface Row {
  id: string
  name: string
  status: string
}

const columns: Column<Row>[] = [
  { key: 'name', header: 'Name', sortable: true, render: (row) => row.name },
  { key: 'status', header: 'Status', render: (row) => row.status },
]

const rows: Row[] = [
  { id: '1', name: 'api.example.com', status: 'Open' },
  { id: '2', name: '<script>alert(1)</script>', status: 'Fixed' },
]

function renderTable(overrides: Partial<DataTableProps<Row>> = {}) {
  const props = {
    columns,
    rows,
    rowKey: (row: Row) => row.id,
    isLoading: false,
    sort: undefined,
    onSortChange: vi.fn(),
    page: 1,
    pageSize: 25,
    totalCount: 2,
    onPageChange: vi.fn(),
    onPageSizeChange: vi.fn(),
    ...overrides,
  }
  render(<DataTable<Row> {...props} />)
  return props
}

describe('DataTable', () => {
  afterEach(() => cleanup())

  it('renders rows and the paging summary', () => {
    renderTable()

    expect(screen.getByText('api.example.com')).toBeTruthy()
    expect(screen.getByText('Showing 1–2 of 2')).toBeTruthy()
  })

  it('renders untrusted values as text, never as HTML', () => {
    renderTable()

    expect(screen.getByText('<script>alert(1)</script>')).toBeTruthy()
    expect(document.querySelector('tbody script')).toBeNull()
  })

  it('requests ascending sort on first click of a sortable header', () => {
    const props = renderTable()

    fireEvent.click(screen.getByRole('button', { name: /name/i }))

    expect(props.onSortChange).toHaveBeenCalledWith('name')
  })

  it('requests descending sort when already sorted ascending', () => {
    const props = renderTable({ sort: 'name' })

    fireEvent.click(screen.getByRole('button', { name: /name/i }))

    expect(props.onSortChange).toHaveBeenCalledWith('-name')
  })

  it('shows the empty state', () => {
    renderTable({ rows: [], totalCount: 0, emptyTitle: 'No findings yet' })

    expect(screen.getByText('No findings yet')).toBeTruthy()
  })
})
