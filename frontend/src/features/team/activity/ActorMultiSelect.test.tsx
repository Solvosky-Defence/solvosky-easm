import { cleanup, fireEvent, render, screen, within } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { ActorMultiSelect, actorSummary } from './ActorMultiSelect'

const actors = [
  { id: 'u1', name: 'Asha', role: 'Analyst' },
  { id: 'u2', name: 'Ravi', role: 'Org Admin' },
]

afterEach(cleanup)

describe('ActorMultiSelect', () => {
  it('summarises the choice on the closed button', () => {
    expect(actorSummary(actors, [])).toBe('Everyone')
    expect(actorSummary(actors, ['u2'])).toBe('Ravi')
    expect(actorSummary(actors, ['u1', 'u2'])).toBe('2 people')
  })

  it('toggles people, selects all and clears', () => {
    const onChange = vi.fn()
    render(<ActorMultiSelect actors={actors} selected={['u1']} onChange={onChange} />)

    fireEvent.click(screen.getByRole('button', { name: 'People: Asha' }))
    expect(screen.getByRole('option', { name: /Asha/, selected: true })).toBeTruthy()

    const list = within(screen.getByRole('listbox'))
    fireEvent.click(list.getByRole('button', { name: /Ravi/ }))
    expect(onChange).toHaveBeenLastCalledWith(['u1', 'u2'])
    fireEvent.click(list.getByRole('button', { name: /Asha/ }))
    expect(onChange).toHaveBeenLastCalledWith([])
    fireEvent.click(screen.getByRole('button', { name: 'Select all' }))
    expect(onChange).toHaveBeenLastCalledWith(['u1', 'u2'])
    fireEvent.click(screen.getByRole('button', { name: 'Clear' }))
    expect(onChange).toHaveBeenLastCalledWith([])

    fireEvent.keyDown(document, { key: 'Escape' })
    expect(screen.queryByRole('listbox')).toBeNull()
  })
})
