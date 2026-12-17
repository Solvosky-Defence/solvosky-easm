import { act, cleanup, fireEvent, render, renderHook, screen } from '@testing-library/react'
import { afterEach, describe, expect, it } from 'vitest'
import { SelectAllCell, SelectRowCell } from './SelectCells'
import { MAX_SELECTED, useRowSelection } from './use-row-selection'
import type { RowSelection } from './use-row-selection'

afterEach(cleanup)

describe('useRowSelection', () => {
  it('ticks and unticks rows, one by one and many at once', () => {
    const { result } = renderHook(() => useRowSelection('a'))
    act(() => result.current.toggle('1'))
    act(() => result.current.setMany(['2', '3'], true))
    expect([...result.current.selected]).toEqual(['1', '2', '3'])
    act(() => result.current.toggle('1'))
    act(() => result.current.setMany(['2'], false))
    expect([...result.current.selected]).toEqual(['3'])
    act(() => result.current.clear())
    expect(result.current.count).toBe(0)
  })

  it(`stops at ${MAX_SELECTED} rows`, () => {
    const { result } = renderHook(() => useRowSelection('a'))
    const ids = Array.from({ length: MAX_SELECTED + 20 }, (_, i) => String(i))
    act(() => result.current.setMany(ids, true))
    expect(result.current.count).toBe(MAX_SELECTED)
    expect(result.current.full).toBe(true)
    act(() => result.current.toggle('extra'))
    expect(result.current.has('extra')).toBe(false)
  })

  it('clears the selection when the search or filters change', () => {
    const { result, rerender } = renderHook(({ scope }) => useRowSelection(scope), {
      initialProps: { scope: 'search=a' },
    })
    act(() => result.current.toggle('1'))
    expect(result.current.count).toBe(1)
    rerender({ scope: 'search=b' })
    expect(result.current.count).toBe(0)
  })
})

function Table({ selection }: { selection: RowSelection }) {
  return (
    <table>
      <thead>
        <tr>
          <SelectAllCell ids={['1', '2']} selection={selection} />
        </tr>
      </thead>
      <tbody>
        <tr>
          <SelectRowCell id="1" label="row 1" selection={selection} />
          <SelectRowCell id={undefined} label="row 2" selection={selection} />
        </tr>
      </tbody>
    </table>
  )
}

describe('tick boxes', () => {
  it('ticks a row, shows the header as mixed, and ticks the whole page', () => {
    const { result } = renderHook(() => useRowSelection('a'))
    const { rerender } = render(<Table selection={result.current} />)

    fireEvent.click(screen.getByRole('checkbox', { name: 'Tick row 1' }))
    rerender(<Table selection={result.current} />)
    expect(
      screen.getByRole('checkbox', { name: 'Untick row 1' }).getAttribute('aria-checked'),
    ).toBe('true')
    expect(
      screen
        .getByRole('checkbox', { name: 'Tick all rows on this page' })
        .getAttribute('aria-checked'),
    ).toBe('mixed')

    fireEvent.click(screen.getByRole('checkbox', { name: 'Tick all rows on this page' }))
    rerender(<Table selection={result.current} />)
    expect(result.current.count).toBe(2)
    expect(
      (screen.getByRole('checkbox', { name: 'Tick row 2' }) as HTMLButtonElement).disabled,
    ).toBe(true) // no finding behind it
  })
})
