import { act, cleanup, fireEvent, render, renderHook, screen } from '@testing-library/react'
import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from 'vitest'
import { useRowSelection } from '../../components/data-table/selection/use-row-selection'
import type { RowSelection } from '../../components/data-table/selection/use-row-selection'
import { FindingBulkActions } from './FindingBulkActions'

const api = vi.hoisted(() => ({ mutate: vi.fn(), download: vi.fn() }))

vi.mock('./bulk-api', () => ({
  useBulkFindingStatus: () => ({ mutate: api.mutate, isPending: false }),
  downloadSelectedFindings: api.download,
}))

// jsdom has no <dialog> modal support yet.
beforeAll(() => {
  if (typeof HTMLDialogElement.prototype.showModal !== 'function') {
    HTMLDialogElement.prototype.showModal = function showModal(this: HTMLDialogElement) {
      this.setAttribute('open', '')
    }
    HTMLDialogElement.prototype.close = function close(this: HTMLDialogElement) {
      this.removeAttribute('open')
    }
  }
})

beforeEach(() => {
  api.mutate.mockReset()
  api.download.mockReset().mockResolvedValue(undefined)
})
afterEach(cleanup)

function ticked(ids: string[]): RowSelection {
  const { result } = renderHook(() => useRowSelection('scope'))
  act(() => result.current.setMany(ids, true))
  return result.current
}

function renderActions(props: Partial<Parameters<typeof FindingBulkActions>[0]> = {}) {
  const onError = vi.fn()
  render(
    <FindingBulkActions
      selection={ticked(['f1', 'f2'])}
      canChangeStatus
      exportUrl="/modules/vulnintel/vulnerabilities/export"
      onError={onError}
      {...props}
    />,
  )
  return onError
}

const openMenu = () => fireEvent.click(screen.getByRole('button', { name: /Bulk actions \(2\)/ }))

describe('FindingBulkActions', () => {
  it('shows nothing while no row is ticked', () => {
    render(
      <FindingBulkActions
        selection={ticked([])}
        canChangeStatus
        exportUrl="/x"
        onError={vi.fn()}
      />,
    )
    expect(screen.queryByRole('button', { name: /Bulk actions/ })).toBeNull()
  })

  it('offers every status, the report and Clear selection', () => {
    renderActions()
    openMenu()
    expect(screen.getAllByRole('menuitem').map((i) => i.textContent)).toEqual([
      'Open',
      'Fixed',
      'Accept Risk',
      'False Positive',
      'Download report (CSV)',
      'Clear selection',
    ])
  })

  it('asks before changing the status of every ticked finding', () => {
    renderActions()
    openMenu()
    fireEvent.click(screen.getByRole('menuitem', { name: 'False Positive' }))
    expect(api.mutate).not.toHaveBeenCalled()
    expect(screen.getByText('Mark 2 findings as False Positive?')).toBeTruthy()
    fireEvent.click(screen.getByRole('button', { name: 'Mark as False Positive' }))
    expect(api.mutate).toHaveBeenCalledWith(
      { ids: ['f1', 'f2'], status: 'False Positive' },
      expect.anything(),
    )
  })

  it('downloads a report of only the ticked rows, as CSV or PDF', () => {
    renderActions({ formats: ['csv', 'pdf'], exportUrl: '/findings/export' })
    openMenu()
    fireEvent.click(screen.getByRole('menuitem', { name: 'Download report (PDF)' }))
    expect(api.download).toHaveBeenCalledWith('/findings/export', ['f1', 'f2'], 'pdf')
  })

  it('leaves out what the user may not do', () => {
    renderActions({ canChangeStatus: false, exportUrl: null })
    openMenu()
    expect(screen.getAllByRole('menuitem').map((i) => i.textContent)).toEqual(['Clear selection'])
  })
})
