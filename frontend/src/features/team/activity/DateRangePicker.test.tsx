import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { DateRangePicker } from './DateRangePicker'

const TODAY = '2026-12-17'

afterEach(cleanup)

function open(value = { from: '', to: '' }) {
  const onChange = vi.fn()
  render(<DateRangePicker value={value} onChange={onChange} today={TODAY} />)
  fireEvent.click(screen.getByRole('button', { name: /^Date range/ }))
  return onChange
}

describe('DateRangePicker', () => {
  it('applies a quick range at once', () => {
    const onChange = open()
    expect(screen.getByRole('dialog', { name: 'Choose dates' })).toBeTruthy()
    fireEvent.click(screen.getByRole('button', { name: 'Last 7 days' }))
    expect(onChange).toHaveBeenCalledWith({ from: '2026-12-11', to: TODAY })
    expect(screen.queryByRole('dialog')).toBeNull()
  })

  it('picks a first and last day on the calendar, then applies', () => {
    const onChange = open()
    expect(screen.getByText('December 2026')).toBeTruthy()
    fireEvent.click(screen.getByRole('button', { name: '3 December 2026' }))
    expect(screen.getByText('Pick the last day')).toBeTruthy()
    fireEvent.click(screen.getByRole('button', { name: '10 December 2026' }))
    expect(screen.getByRole('button', { name: '5 December 2026', pressed: true })).toBeTruthy()
    fireEvent.click(screen.getByRole('button', { name: 'Apply' }))
    expect(onChange).toHaveBeenCalledWith({ from: '2026-12-03', to: '2026-12-10' })
  })

  it('does not offer future days or months, and moves back a month', () => {
    open()
    expect(
      (screen.getByRole('button', { name: '18 December 2026' }) as HTMLButtonElement).disabled,
    ).toBe(true)
    expect((screen.getByRole('button', { name: 'Next month' }) as HTMLButtonElement).disabled).toBe(
      true,
    )
    fireEvent.click(screen.getByRole('button', { name: 'Previous month' }))
    expect(screen.getByText('November 2026')).toBeTruthy()
  })

  it('shows the chosen range on the button and clears it', () => {
    const onChange = vi.fn()
    render(
      <DateRangePicker
        value={{ from: '2026-12-01', to: TODAY }}
        onChange={onChange}
        today={TODAY}
      />,
    )
    expect(screen.getByRole('button', { name: 'Date range: 1 – 17 Dec 2026' })).toBeTruthy()
    fireEvent.click(screen.getByRole('button', { name: 'Clear dates' }))
    expect(onChange).toHaveBeenCalledWith({ from: '', to: '' })
  })
})
