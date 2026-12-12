import { cleanup, render, screen } from '@testing-library/react'
import { afterEach, describe, expect, it } from 'vitest'
import { Cell } from './cells'
import type { CellKind, ResultRow } from './types'

afterEach(cleanup)

const base: ResultRow = { id: 'SW-CP-1', severity: 'low', status: 'Open' }

function show(kind: CellKind, field: string, value: unknown, row: Partial<ResultRow> = {}) {
  return render(
    <Cell
      kind={kind}
      field={field}
      header={field}
      value={value}
      row={{ ...base, ...row } as ResultRow}
      readOnly={false}
      actions={{ onStatusChange: () => {} }}
    />,
  )
}

describe('module cells', () => {
  it('says "Unknown" when no host name points to an open port', () => {
    show('hostList', 'hosts', [])
    expect(screen.getByText('Unknown')).toBeTruthy()
    cleanup()
    show('hostList', 'hosts', ['shop.example.com'])
    expect(screen.getByText('shop.example.com')).toBeTruthy()
  })

  it('shows the subdomain state as a signal icon with a readable label', () => {
    show('liveState', 'state', 'Active')
    expect(screen.getByTitle('Active – resolving')).toBeTruthy()
    cleanup()
    show('liveState', 'state', 'Inactive')
    expect(screen.getByTitle('Inactive – no longer resolving')).toBeTruthy()
    cleanup()
    show('liveState', 'state', 'New')
    expect(screen.getByText('New')).toBeTruthy()
    cleanup()
    show('liveState', 'state', 'Odd')
    expect(screen.getByText('Odd')).toBeTruthy() // unknown states stay plain text
  })

  it('colours the days left like the SSL lock of the same row', () => {
    const { container } = show('days', 'daysLeft', 78, { sslTone: 'good' })
    expect(container.firstElementChild!.className).toContain('text-emerald')
    cleanup()
    const expiring = show('days', 'daysLeft', 78, { sslTone: 'warn' })
    expect(expiring.container.firstElementChild!.className).toContain('text-amber')
    cleanup()
    const noLock = show('days', 'daysLeft', 10)
    expect(noLock.container.firstElementChild!.className).toContain('text-high') // by urgency without a lock
  })
})
