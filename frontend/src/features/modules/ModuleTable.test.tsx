import { act, cleanup, fireEvent, render, renderHook, screen, within } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { useRowSelection } from '../../components/data-table/selection/use-row-selection'
import { ModuleTable } from './ModuleTable'
import type { ModuleViewSpec, ResultRow, Severity, FindingStatus } from './types'

const spec: ModuleViewSpec['table'] = {
  title: 'Open Port Inventory',
  searchPlaceholder: 'Search records…',
  takedown: true,
  columns: [
    { key: 'id', header: 'Alert ID', kind: 'id' },
    { key: 'asset', header: 'Asset / IP', kind: 'mono', subKey: 'note' },
    { key: 'port', header: 'Port', kind: 'monoStrong' },
    { key: 'service', header: 'Service', kind: 'text', optional: true },
    { key: 'impact', header: 'Impact', kind: 'longText' },
    { key: 'secret', header: 'Secret', kind: 'masked' },
    { key: 'status', header: 'Status', kind: 'status' },
    { key: 'severity', header: 'Risk level', kind: 'severity' },
    { key: 'actions', header: 'Actions', kind: 'actions' },
  ],
}

const severities: Severity[] = ['low', 'critical', 'medium', 'high']
const statuses: FindingStatus[] = ['Open', 'Fixed', 'Open', 'Accept Risk']

const rows: ResultRow[] = Array.from({ length: 23 }, (_, i) => ({
  id: `PORT-${1001 + i}`,
  asset: `203.0.113.${i + 1}`,
  note: `Edge host ${i + 1}`,
  port: String([22, 443, 8080, 3389][i % 4]),
  service: ['ssh', 'https', 'http-proxy', 'rdp'][i % 4] ?? 'ssh',
  impact: i === 0 ? 'A'.repeat(120) : 'Short impact',
  secret: 'pass hash: ••••',
  severity: severities[i % 4] ?? 'low',
  status: statuses[i % 4] ?? 'Open',
}))

function renderTable(overrides: Partial<Parameters<typeof ModuleTable>[0]> = {}) {
  const props = {
    spec,
    rows,
    readOnly: false,
    emptyTitle: 'No results yet',
    onStatusChange: vi.fn(),
    onOpen: vi.fn(),
    onComments: vi.fn(),
    onTakedown: vi.fn(),
    onReveal: vi.fn(),
    onViewText: vi.fn(),
    ...overrides,
  }
  render(<ModuleTable {...props} />)
  return props
}

const bodyRows = () => within(document.querySelector('tbody')!).queryAllByRole('row')
const firstIds = () => bodyRows().map((r) => within(r).getAllByRole('cell')[0]!.textContent)

describe('ModuleTable', () => {
  afterEach(() => cleanup())

  it('shows 10 rows per page with the template footer', () => {
    renderTable()

    expect(bodyRows()).toHaveLength(10)
    expect(screen.getByText('Page 1 of 3 · Total 23 entries')).toBeTruthy()

    fireEvent.click(screen.getByRole('button', { name: 'Next page' }))
    fireEvent.click(screen.getByRole('button', { name: 'Next page' }))
    expect(bodyRows()).toHaveLength(3)
    expect((screen.getByRole('button', { name: 'Next page' }) as HTMLButtonElement).disabled).toBe(
      true,
    )

    fireEvent.change(screen.getByRole('combobox', { name: 'Rows per page' }), {
      target: { value: '25' },
    })
    expect(screen.getByText('Page 1 of 1 · Total 23 entries')).toBeTruthy()
  })

  it('sorts severity by meaning, numbers numerically, and toggles direction', () => {
    renderTable({ rows: rows.slice(0, 4) })

    fireEvent.click(screen.getByRole('button', { name: /risk level/i }))
    expect(firstIds()).toEqual(['PORT-1002', 'PORT-1004', 'PORT-1003', 'PORT-1001']) // critical, high, medium, low
    expect(
      screen.getByRole('columnheader', { name: /risk level/i }).getAttribute('aria-sort'),
    ).toBe('ascending')

    fireEvent.click(screen.getByRole('button', { name: /^port/i }))
    expect(firstIds()).toEqual(['PORT-1001', 'PORT-1002', 'PORT-1004', 'PORT-1003']) // 22, 443, 3389, 8080
    fireEvent.click(screen.getByRole('button', { name: /^port/i }))
    expect(firstIds()[0]).toBe('PORT-1003')
  })

  it('never offers sorting on the actions column', () => {
    renderTable()
    expect(
      within(screen.getByRole('columnheader', { name: 'Actions' })).queryByRole('button'),
    ).toBeNull()
  })

  it('filters by status and risk level and resets', () => {
    renderTable()

    fireEvent.click(screen.getByRole('button', { name: 'Filter table' }))
    fireEvent.change(screen.getByRole('combobox', { name: 'Filter by status' }), {
      target: { value: 'Fixed' },
    })
    expect(screen.getByText('Page 1 of 1 · Total 6 entries')).toBeTruthy()

    fireEvent.change(screen.getByRole('combobox', { name: 'Filter by risk level' }), {
      target: { value: 'low' },
    })
    expect(screen.getByText('Page 1 of 1 · Total 0 entries')).toBeTruthy()
    expect(screen.getByText('No matching records')).toBeTruthy()

    fireEvent.click(screen.getByRole('button', { name: 'Reset' }))
    expect(screen.getByText('Page 1 of 3 · Total 23 entries')).toBeTruthy()
  })

  it('filters by any repeating column value, with counts, and resets', () => {
    renderTable()

    fireEvent.click(screen.getByRole('button', { name: 'Filter table' }))
    const service = screen.getByRole('combobox', { name: 'Filter by service' })
    expect(within(service).getByRole('option', { name: 'ssh (6)' })).toBeTruthy()
    fireEvent.change(service, { target: { value: 'ssh' } })
    expect(screen.getByText('Page 1 of 1 · Total 6 entries')).toBeTruthy()

    fireEvent.change(screen.getByRole('combobox', { name: 'Filter by port' }), {
      target: { value: '443' },
    })
    expect(screen.getByText('Page 1 of 1 · Total 0 entries')).toBeTruthy()
    // Long text and secrets are searched, not offered as filters.
    expect(screen.queryByRole('combobox', { name: 'Filter by impact' })).toBeNull()
    expect(screen.queryByRole('combobox', { name: 'Filter by secret' })).toBeNull()

    fireEvent.click(screen.getByRole('button', { name: 'Reset' }))
    expect(screen.getByText('Page 1 of 3 · Total 23 entries')).toBeTruthy()
  })

  it('lets every column but the Alert ID and actions be hidden and shown again', () => {
    renderTable()

    fireEvent.click(screen.getByRole('button', { name: 'Toggle columns' }))
    expect(screen.queryByRole('checkbox', { name: 'Actions' })).toBeNull()
    fireEvent.click(screen.getByRole('checkbox', { name: 'Port' }))
    expect(screen.queryByRole('columnheader', { name: /port/i })).toBeNull()
    fireEvent.click(screen.getByRole('button', { name: 'Show all' }))
    expect(screen.getByRole('columnheader', { name: /port/i })).toBeTruthy()
  })

  it('searches across values and goes back to page 1', () => {
    renderTable()

    fireEvent.click(screen.getByRole('button', { name: 'Next page' }))
    fireEvent.change(screen.getByRole('searchbox'), { target: { value: 'rdp' } })
    expect(screen.getByText('Page 1 of 1 · Total 5 entries')).toBeTruthy()
  })

  it('hides optional columns from the eye menu only', () => {
    renderTable()

    fireEvent.click(screen.getByRole('button', { name: 'Toggle columns' }))
    expect(screen.queryByRole('checkbox', { name: 'Alert ID' })).toBeNull()
    fireEvent.click(screen.getByRole('checkbox', { name: 'Service' }))
    expect(screen.queryByRole('columnheader', { name: /service/i })).toBeNull()
  })

  it('wires the row actions: details, status, comments, takedown, view and reveal', () => {
    const props = renderTable({ commentCounts: { 'PORT-1001': 2 } })
    const first = bodyRows()[0]!

    fireEvent.click(within(first).getByRole('button', { name: 'Open details of PORT-1001' }))
    expect(props.onOpen).toHaveBeenCalledWith(rows[0])

    fireEvent.change(within(first).getByRole('combobox', { name: 'Status of PORT-1001' }), {
      target: { value: 'False Positive' },
    })
    expect(props.onStatusChange).toHaveBeenCalledWith('PORT-1001', 'False Positive')

    fireEvent.click(within(first).getByRole('button', { name: 'Comments for PORT-1001' }))
    expect(props.onComments).toHaveBeenCalledWith(rows[0])
    expect(
      within(first).getByRole('button', { name: 'Comments for PORT-1001' }).textContent,
    ).toContain('2')

    fireEvent.click(within(first).getByRole('button', { name: 'Request takedown for PORT-1001' }))
    expect(props.onTakedown).toHaveBeenCalledWith(rows[0])

    fireEvent.click(within(first).getByRole('button', { name: /view full impact/i }))
    expect(props.onViewText).toHaveBeenCalledWith('Impact', 'A'.repeat(120))
    expect(within(bodyRows()[1]!).queryByRole('button', { name: /view full impact/i })).toBeNull() // short text

    fireEvent.click(within(first).getByRole('button', { name: /click to reveal secret/i }))
    expect(props.onReveal).toHaveBeenCalledWith(rows[0], 'secret')
  })

  it('opens the row details instead of a popup when rows expand', () => {
    const props = renderTable({ renderExpanded: (row) => <p>Evidence of {row.id}</p> })
    const first = bodyRows()[0]!

    fireEvent.click(within(first).getByRole('button', { name: /view full impact/i }))
    expect(props.onViewText).not.toHaveBeenCalled()
    expect(screen.getByText('Evidence of PORT-1001')).toBeTruthy()

    fireEvent.click(within(bodyRows()[0]!).getByRole('button', { name: /hide full impact/i }))
    expect(screen.queryByText('Evidence of PORT-1001')).toBeNull()
  })

  it('shows the sub-text line under a value', () => {
    renderTable()
    expect(within(bodyRows()[0]!).getByText('Edge host 1')).toBeTruthy()
  })

  it('disables status and takedown when read-only, and hides takedown when the page has none', () => {
    renderTable({ readOnly: true })
    const first = bodyRows()[0]!
    expect(
      (within(first).getByRole('combobox', { name: 'Status of PORT-1001' }) as HTMLSelectElement)
        .disabled,
    ).toBe(true)
    expect(
      (within(first).getByRole('button', { name: /request takedown/i }) as HTMLButtonElement)
        .disabled,
    ).toBe(true)
    cleanup()

    renderTable({ spec: { ...spec, takedown: false } })
    expect(screen.queryByRole('button', { name: /request takedown/i })).toBeNull()
  })

  it('renders untrusted values as text, never as HTML', () => {
    const evil = {
      ...rows[0]!,
      asset: '<img src=x onerror=alert(1)>',
      note: '<script>alert(1)</script>',
    }
    renderTable({ rows: [evil] })

    expect(screen.getByText('<img src=x onerror=alert(1)>')).toBeTruthy()
    expect(document.querySelector('tbody img, tbody script')).toBeNull()
  })

  it('shows the empty state without rows', () => {
    renderTable({ rows: [] })
    expect(screen.getByText('No results yet')).toBeTruthy()
    expect(screen.getByText('Page 1 of 1 · Total 0 entries')).toBeTruthy()
  })

  it('puts a tick box before every row and shows the bulk actions', () => {
    const { result } = renderHook(() => useRowSelection('ports'))
    const withIds = rows.map((r, i) => ({ ...r, findingId: `f-${i}` }))
    renderTable({
      rows: withIds,
      selection: result.current,
      bulkActions: <button type="button">Bulk actions</button>,
    })

    expect(screen.getByRole('button', { name: 'Bulk actions' })).toBeTruthy()
    expect(screen.getAllByRole('checkbox', { name: /^Tick row PORT-/ })).toHaveLength(10)
    fireEvent.click(screen.getByRole('checkbox', { name: 'Tick row PORT-1001' }))
    expect(result.current.has('f-0')).toBe(true)
    act(() => result.current.clear())
    fireEvent.click(screen.getByRole('checkbox', { name: 'Tick all rows on this page' }))
    expect(result.current.count).toBe(10) // the page shown, not all 23 results
  })
})
