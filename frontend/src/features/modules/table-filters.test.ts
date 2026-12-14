import { describe, expect, it } from 'vitest'
import { columnFilters } from './findings-api'
import {
  cellValues,
  columnOptions,
  filterableColumns,
  hideableColumns,
  matchesColumns,
} from './table-filters'
import type { ColumnSpec, ResultRow } from './types'

const columns: ColumnSpec[] = [
  { key: 'id', header: 'Alert ID', kind: 'id' },
  { key: 'domain', header: 'Asset', kind: 'domain' },
  { key: 'service', header: 'Service', kind: 'text' },
  { key: 'hosts', header: 'Domain', kind: 'hostList' },
  { key: 'impact', header: 'Impact', kind: 'longText' },
  { key: 'status', header: 'Status', kind: 'status' },
  { key: 'actions', header: 'Actions', kind: 'actions' },
]

const row = (service: string, hosts: string[]): ResultRow =>
  ({ id: service, severity: 'low', status: 'Open', service, hosts }) as ResultRow

describe('table filters', () => {
  it('offers dropdowns for repeating values only, and hides everything but the ID and actions', () => {
    expect(filterableColumns(columns).map((c) => c.key)).toEqual(['service', 'hosts'])
    expect(hideableColumns(columns).map((c) => c.key)).toEqual([
      'domain',
      'service',
      'hosts',
      'impact',
      'status',
    ])
  })

  it('counts each value once per row, most common first, without placeholders', () => {
    const rows = [row('SSH', ['a.com', 'b.com']), row('HTTP', ['a.com']), row('SSH', [])]
    expect(columnOptions(rows, ['service', 'hosts'])).toEqual({
      service: [
        { name: 'SSH', value: 2 },
        { name: 'HTTP', value: 1 },
      ],
      hosts: [
        { name: 'a.com', value: 2 },
        { name: 'b.com', value: 1 },
      ],
    })
    expect(cellValues('—')).toEqual(['—'])
    expect(columnOptions([row('—', [])], ['service'])).toEqual({ service: [] })
  })

  it('matches whole values in any case, and every chosen column', () => {
    const r = row('SSH', ['a.com'])
    expect(matchesColumns(r, { service: 'ssh' })).toBe(true)
    expect(matchesColumns(r, { service: 'ssh', hosts: 'a.com' })).toBe(true)
    expect(matchesColumns(r, { service: 'SS' })).toBe(false)
    expect(matchesColumns(r, { service: '' })).toBe(true)
  })

  it('sends the chosen values to the API as column:value', () => {
    expect(columnFilters({ service: 'SSH', hosts: '', port: '22' })).toEqual([
      'service:SSH',
      'port:22',
    ])
  })
})
