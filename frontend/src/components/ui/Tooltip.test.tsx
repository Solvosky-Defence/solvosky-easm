import { cleanup, render, screen } from '@testing-library/react'
import { afterEach, describe, expect, it } from 'vitest'
import { IconButton } from '../../features/admin/ui'
import { Tooltip } from './Tooltip'

afterEach(cleanup)

describe('Tooltip', () => {
  it('describes its control for screen readers', () => {
    render(
      <Tooltip label="Suspend">
        <button type="button" aria-label="Suspend Bank">
          x
        </button>
      </Tooltip>,
    )
    const tip = screen.getByRole('tooltip')
    expect(tip.textContent).toBe('Suspend')
    expect(
      screen.getByRole('button', { name: 'Suspend Bank' }).getAttribute('aria-describedby'),
    ).toBe(tip.id)
  })

  it('replaces the plain browser title on icon buttons', () => {
    render(<IconButton aria-label="Edit Bank" title="Edit" />)
    const button = screen.getByRole('button', { name: 'Edit Bank' })
    expect(button.getAttribute('title')).toBeNull()
    expect(screen.getByRole('tooltip').textContent).toBe('Edit')
  })

  it('adds nothing without a title', () => {
    render(<IconButton aria-label="Close" />)
    expect(screen.queryByRole('tooltip')).toBeNull()
  })
})
