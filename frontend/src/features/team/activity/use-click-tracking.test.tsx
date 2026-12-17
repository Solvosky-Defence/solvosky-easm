import { act, cleanup, render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { CLICK_BATCH, CLICK_FLUSH_MS, useClickTracking } from './use-click-tracking'

const state = vi.hoisted(() => ({ record: vi.fn() }))

vi.mock('./api', () => ({ recordClicks: state.record }))

function Page({ enabled = true }: { enabled?: boolean }) {
  useClickTracking(enabled)
  return (
    <main>
      <h1>Findings</h1>
      <button type="button">Export CSV</button>
      <input aria-label="Search" defaultValue="typed text" />
    </main>
  )
}

function renderAt(path: string, enabled = true) {
  return render(
    <MemoryRouter initialEntries={[path]}>
      <Page enabled={enabled} />
    </MemoryRouter>,
  )
}

afterEach(() => {
  cleanup()
  state.record.mockReset()
  vi.useRealTimers()
})

describe('useClickTracking', () => {
  it('sends the page and the control label in batches every few seconds', () => {
    vi.useFakeTimers()
    renderAt('/app/findings')

    act(() => screen.getByRole('button', { name: 'Export CSV' }).click())
    act(() => screen.getByLabelText('Search').click())
    expect(state.record).not.toHaveBeenCalled()

    act(() => vi.advanceTimersByTime(CLICK_FLUSH_MS))
    expect(state.record).toHaveBeenCalledWith([
      { path: '/app/findings', title: 'Findings', label: 'Export CSV' },
    ])
  })

  it('sends at once when a full batch is waiting, and the rest when leaving', () => {
    vi.useFakeTimers()
    const { unmount } = renderAt('/app/findings')
    const button = screen.getByRole('button', { name: 'Export CSV' })

    act(() => {
      for (let i = 0; i < CLICK_BATCH + 1; i++) button.click()
    })
    expect(state.record).toHaveBeenCalledTimes(1)
    expect(state.record.mock.calls[0]![0]).toHaveLength(CLICK_BATCH)

    unmount()
    expect(state.record).toHaveBeenCalledTimes(2)
    expect(state.record.mock.calls[1]![0]).toHaveLength(1)
  })

  it('records nothing when off, or outside the workspace', () => {
    vi.useFakeTimers()
    renderAt('/app/findings', false)
    act(() => screen.getByRole('button', { name: 'Export CSV' }).click())
    renderAt('/admin/organizations')
    act(() => screen.getAllByRole('button', { name: 'Export CSV' })[1]!.click())
    act(() => vi.advanceTimersByTime(CLICK_FLUSH_MS * 2))
    expect(state.record).not.toHaveBeenCalled()
  })
})
