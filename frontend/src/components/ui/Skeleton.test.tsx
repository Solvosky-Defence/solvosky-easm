import { cleanup, render, screen } from '@testing-library/react'
import { afterEach, describe, expect, it } from 'vitest'
import { AdminTable } from '../../features/admin/AdminTable'
import type { AdminColumn } from '../../features/admin/AdminTable'
import { ModuleTable } from '../../features/modules/ModuleTable'
import type { ModuleViewSpec } from '../../features/modules/types'
import { ChartSkeleton, TableSkeleton } from './Skeleton'
import { StatCard } from './StatCard'

interface Row {
  id: string
  name: string
}

const columns: AdminColumn<Row>[] = [
  { key: 'name', header: 'Organization', render: (r) => r.name },
  { key: 'status', header: 'Status', render: () => 'Active' },
  { key: 'plan', header: 'Plan', render: () => 'Starter' },
]

const moduleSpec: ModuleViewSpec['table'] = {
  title: 'Subdomain Inventory',
  searchPlaceholder: 'Search…',
  columns: [
    { key: 'id', header: 'Alert ID', kind: 'id' },
    { key: 'subdomain', header: 'Subdomain', kind: 'domain' },
    { key: 'status', header: 'Status', kind: 'status' },
  ],
}

const noop = () => {}

describe('skeleton loaders', () => {
  afterEach(() => cleanup())

  it('show placeholder rows under the real header while a CPanel table loads, then the data', () => {
    const { rerender } = render(
      <AdminTable rows={undefined} isLoading columns={columns} rowKey={(r) => r.id} />,
    )
    expect(screen.getByText('Organization')).toBeTruthy() // header stays
    expect(screen.getByRole('status').textContent).toBe('Loading…')
    expect(document.querySelectorAll('tbody tr[aria-hidden="true"]').length).toBeGreaterThan(0)
    expect(document.querySelector('tbody tr[aria-hidden="true"]')!.children.length).toBe(3)
    expect(screen.queryByText('No records yet')).toBeNull() // no empty state while loading

    rerender(
      <AdminTable
        rows={[{ id: '1', name: 'Kukarwada' }]}
        isLoading={false}
        columns={columns}
        rowKey={(r) => r.id}
      />,
    )
    expect(screen.queryByRole('status')).toBeNull()
    expect(screen.getByText('Kukarwada')).toBeTruthy()
  })

  it('show placeholder rows in module tables, without the empty message', () => {
    render(
      <ModuleTable
        spec={moduleSpec}
        rows={[]}
        readOnly
        loading
        emptyTitle="No results yet"
        onStatusChange={noop}
        onOpen={noop}
        onComments={noop}
      />,
    )
    expect(screen.getByRole('status').textContent).toBe('Loading…')
    expect(screen.queryByText('No results yet')).toBeNull()
  })

  it('show a placeholder instead of a number on stat cards', () => {
    render(<StatCard label="Total subdomains" value={5} loading />)
    expect(screen.getByRole('status').textContent).toBe('Loading Total subdomains…')
    expect(screen.queryByText('5')).toBeNull()
  })

  it('announce loading once and hide the shapes from screen readers', () => {
    render(
      <>
        <TableSkeleton columns={4} rows={3} label="Loading organizations…" />
        <ChartSkeleton kind="donut" />
      </>,
    )
    const statuses = screen.getAllByRole('status')
    expect(statuses.map((s) => s.textContent)).toEqual(['Loading organizations…', 'Loading…'])
    for (const shape of document.querySelectorAll('.skeleton')) {
      expect(shape.getAttribute('aria-hidden')).toBe('true')
    }
  })
})
