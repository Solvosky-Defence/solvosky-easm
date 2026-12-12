import { cleanup, render, screen } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { WidgetBoundary } from './WidgetBoundary'

afterEach(cleanup)

function Broken(): never {
  throw new Error('bad data')
}

describe('WidgetBoundary', () => {
  it('shows its children when they render', () => {
    render(
      <WidgetBoundary name="Findings age">
        <p>fine</p>
      </WidgetBoundary>,
    )
    expect(screen.getByText('fine').textContent).toBe('fine')
  })

  it('keeps a failing widget inside its own box', () => {
    const quiet = vi.spyOn(console, 'error').mockImplementation(() => {})
    render(
      <WidgetBoundary name="Findings age">
        <Broken />
      </WidgetBoundary>,
    )
    expect(screen.getByRole('alert').textContent).toContain('Findings age could not be shown')
    quiet.mockRestore()
  })
})
