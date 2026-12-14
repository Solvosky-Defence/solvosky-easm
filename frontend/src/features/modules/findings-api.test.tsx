import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { hostLink } from './text'
import { ModuleTable } from './ModuleTable'
import type { ModuleTableQuery } from './ModuleTable'
import {
  SORTABLE_KEYS,
  changedFields,
  sortableKeysFor,
  toActivity,
  toApiSeverity,
  toApiStatus,
  toResultRow,
  toUiStatus,
} from './findings-api'
import type { FindingEvent, FindingRow } from './findings-api'
import type { ModuleViewSpec } from './types'

const finding: FindingRow = {
  findingId: '0193f2b4-0000-7000-8000-000000000001',
  reference: 'AS-SD-2026-0001',
  severity: 'High',
  status: 'AcceptedRisk',
  title: 'shop.example.com',
  note: 'Possible takeover',
  firstSeenAt: '2026-12-01T06:30:00Z',
  lastSeenAt: '2026-12-01T06:30:00Z',
  comments: 2,
  data: {
    subdomain: 'shop.example.com',
    note: 'Possible takeover',
    ip: '203.0.113.10',
    ips: ['203.0.113.10'],
    state: 'Active',
    remainingDays: null,
    detected: '2026-12-01',
  },
}

describe('findings API mapping', () => {
  it('turns an API row into a module table row', () => {
    const row = toResultRow(finding)
    expect(row.id).toBe('AS-SD-2026-0001')
    expect(row.findingId).toBe(finding.findingId)
    expect(row.severity).toBe('high')
    expect(row.status).toBe('Accept Risk')
    expect(row.subdomain).toBe('shop.example.com')
    expect(row.remainingDays).toBe('')
    expect(row.comments).toBe(2)
  })

  it('maps statuses and severities both ways', () => {
    expect(toApiStatus('False Positive')).toBe('FalsePositive')
    expect(toApiStatus('Accept Risk')).toBe('AcceptedRisk')
    expect(toUiStatus('Fixed')).toBe('Fixed')
    expect(toApiSeverity('critical')).toBe('Critical')
  })

  it('describes history entries, naming the person or the scanner', () => {
    const events: FindingEvent[] = [
      {
        id: '1',
        kind: 'Created',
        to: 'High',
        text: 'Possible takeover',
        at: '2026-12-01T06:30:00Z',
      },
      {
        id: '2',
        kind: 'StatusChanged',
        from: 'Open',
        to: 'Accept Risk',
        actorName: 'Priya',
        at: '2026-12-01T07:00:00Z',
      },
      {
        id: '3',
        kind: 'Comment',
        text: '<b>checked</b>',
        actorName: 'Priya',
        at: '2026-12-01T07:00:00Z',
      },
      {
        id: '4',
        kind: 'AutoResolved',
        text: 'Not seen in 2 scans in a row',
        at: '2026-12-03T07:00:00Z',
      },
    ]
    const activity = toActivity(events)
    expect(activity.map((a) => a.kind)).toEqual(['status', 'status', 'comment', 'status'])
    expect(activity[0]?.text).toContain('— scanner')
    expect(activity[1]?.text).toBe('Status changed from Open to Accept Risk — Priya')
    expect(activity[2]?.text).toBe('<b>checked</b> — Priya')
    expect(activity[3]?.text).toContain('Resolved automatically')
  })

  it('only offers sorting the API supports', () => {
    expect(SORTABLE_KEYS.has('remainingDays')).toBe(true)
    expect(SORTABLE_KEYS.has('ip')).toBe(false)
  })

  it('sorts "state" on the server only for Subdomain Mapper (asset state)', () => {
    expect(sortableKeysFor('assetscope/subdomain-mapper').has('state')).toBe(true)
    expect(sortableKeysFor('surfacewatch/subdomain-takeover').has('state')).toBe(false)
    expect(sortableKeysFor('surfacewatch/subdomain-takeover').has('subdomain')).toBe(true)
  })
})

const spec: ModuleViewSpec['table'] = {
  title: 'Subdomain Inventory',
  searchPlaceholder: 'Search subdomains…',
  columns: [
    { key: 'id', header: 'Alert ID', kind: 'id' },
    { key: 'subdomain', header: 'Subdomain', kind: 'domain', subKey: 'note' },
    { key: 'ip', header: 'IP', kind: 'mono' },
    { key: 'status', header: 'Status', kind: 'status' },
    { key: 'severity', header: 'Severity', kind: 'severity' },
    { key: 'actions', header: 'Actions', kind: 'actions' },
  ],
}

describe('hostLink', () => {
  it('links plain host names over HTTPS', () => {
    expect(hostLink('netbanking.Example.co.in')).toBe('https://netbanking.example.co.in/')
    expect(hostLink('xn--80ak6aa92e.com')).toBe('https://xn--80ak6aa92e.com/')
  })

  it('never links anything that is not a plain host name', () => {
    for (const value of [
      'javascript:alert(1)',
      'https://example.com',
      'example.com/path',
      'user@example.com',
      'exa mple.com',
      '—',
      '',
      'localhost',
      '203.0.113.10',
    ]) {
      expect(hostLink(value)).toBeNull()
    }
  })
})

describe('ModuleTable in server mode', () => {
  afterEach(() => cleanup())

  function renderServer(total = 37) {
    const onQueryChange = vi.fn<(query: ModuleTableQuery) => void>()
    render(
      <ModuleTable
        spec={spec}
        rows={[toResultRow(finding)]}
        readOnly={false}
        emptyTitle="No results yet"
        onStatusChange={vi.fn()}
        onOpen={vi.fn()}
        onComments={vi.fn()}
        server={{ total, onQueryChange, sortableKeys: SORTABLE_KEYS }}
      />,
    )
    return onQueryChange
  }

  it('shows the API total and reports paging, search and sort to the page', () => {
    const onQueryChange = renderServer()
    expect(screen.getByText(/Page 1 of 4 · Total 37 entries/)).toBeTruthy()
    expect(onQueryChange).toHaveBeenLastCalledWith(
      expect.objectContaining({ page: 1, pageSize: 10, search: '', sort: null, columns: {} }),
    )

    fireEvent.click(screen.getByRole('button', { name: 'Next page' }))
    expect(onQueryChange).toHaveBeenLastCalledWith(expect.objectContaining({ page: 2 }))

    fireEvent.change(screen.getByPlaceholderText('Search subdomains…'), {
      target: { value: 'shop' },
    })
    expect(onQueryChange).toHaveBeenLastCalledWith(
      expect.objectContaining({ page: 1, search: 'shop' }),
    )

    fireEvent.click(screen.getByRole('button', { name: /Subdomain/ }))
    expect(onQueryChange).toHaveBeenLastCalledWith(
      expect.objectContaining({ sort: { key: 'subdomain', dir: 'asc' } }),
    )
  })

  it('opens a discovered subdomain in a new tab, safely', () => {
    renderServer(1)
    // Found by its exact address (an unanchored host pattern was flagged by code scanning).
    const link = screen
      .getAllByRole('link')
      .find((a) => a.getAttribute('href') === 'https://shop.example.com/')
    if (!link) throw new Error('subdomain link not found')
    expect(link.getAttribute('target')).toBe('_blank')
    expect(link.getAttribute('rel')).toContain('noopener')
    expect(link.getAttribute('rel')).toContain('noreferrer')
  })

  it('does not filter or slice the rows itself, and only sorts supported columns', () => {
    renderServer(1)
    expect(screen.getByText('shop.example.com')).toBeTruthy()
    expect(screen.queryByRole('button', { name: /^IP/ })).toBeNull()
  })
})

describe('changedFields', () => {
  const at = (data: Record<string, unknown>) => ({
    id: 'x',
    kind: 'subdomain',
    data,
    observedAt: '2026-12-02T06:30:00Z',
  })

  it('lists only the fields that changed', () => {
    const before = at({ addresses: ['203.0.113.9'], http: 200, title: 'Shop' })
    const after = at({ addresses: ['203.0.113.10'], http: 200, title: 'Shop' })
    expect(changedFields(after, before)).toEqual([
      { field: 'addresses', from: ['203.0.113.9'], to: ['203.0.113.10'] },
    ])
  })

  it('treats every value as new on the first observation', () => {
    expect(changedFields(at({ http: 200 })).map((c) => c.field)).toEqual(['http'])
  })
})
