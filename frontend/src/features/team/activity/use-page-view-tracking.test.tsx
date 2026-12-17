import { act, renderHook } from '@testing-library/react'
import type { ReactNode } from 'react'
import { MemoryRouter } from 'react-router'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { PAGE_VIEW_DELAY_MS, usePageViewTracking } from './use-page-view-tracking'

const state = vi.hoisted(() => ({ record: vi.fn() }))

vi.mock('./api', () => ({ recordPageView: state.record }))

function setup(path: string, enabled = true) {
  const wrapper = ({ children }: { children: ReactNode }) => (
    <MemoryRouter initialEntries={[path]}>{children}</MemoryRouter>
  )
  return renderHook(() => usePageViewTracking(enabled), { wrapper })
}

afterEach(() => {
  state.record.mockReset()
  vi.useRealTimers()
})

describe('usePageViewTracking', () => {
  it('records the page with its title once it has settled', () => {
    vi.useFakeTimers()
    setup('/app/findings?severity=High')

    expect(state.record).not.toHaveBeenCalled()
    act(() => vi.advanceTimersByTime(PAGE_VIEW_DELAY_MS))
    expect(state.record).toHaveBeenCalledWith('/app/findings', 'Findings')
  })

  it('records nothing when off, or outside the workspace', () => {
    vi.useFakeTimers()
    setup('/app/findings', false)
    setup('/admin/organizations')
    act(() => vi.advanceTimersByTime(PAGE_VIEW_DELAY_MS * 2))
    expect(state.record).not.toHaveBeenCalled()
  })
})
