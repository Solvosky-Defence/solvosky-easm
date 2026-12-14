import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { afterEach, beforeAll, describe, expect, it, vi } from 'vitest'
import { RemoveIdentifierDialog } from './RemoveIdentifierDialog'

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

afterEach(cleanup)

function open() {
  const onRemove = vi.fn()
  const onClose = vi.fn()
  render(<RemoveIdentifierDialog value="koyana.bank.in" onRemove={onRemove} onClose={onClose} />)
  return { onRemove, onClose }
}

describe('RemoveIdentifierDialog', () => {
  it('removes only the identifier by default, keeping its data', () => {
    const { onRemove, onClose } = open()
    expect(
      (screen.getByRole('radio', { name: /Remove only the identifier/ }) as HTMLInputElement)
        .checked,
    ).toBe(true)
    fireEvent.click(screen.getByRole('button', { name: 'Remove identifier' }))
    expect(onRemove).toHaveBeenCalledWith('identifier')
    expect(onClose).toHaveBeenCalled()
  })

  it('deletes the data only after the identifier is typed', () => {
    const { onRemove } = open()
    fireEvent.click(screen.getByRole('radio', { name: /Remove the identifier and all its data/ }))

    fireEvent.click(screen.getByRole('button', { name: 'Delete identifier and data' }))
    expect(onRemove).not.toHaveBeenCalled()
    expect(screen.getByRole('alert').textContent).toContain('Type koyana.bank.in to confirm')

    fireEvent.change(screen.getByRole('textbox'), { target: { value: 'koyana.bank.in' } })
    fireEvent.click(screen.getByRole('button', { name: 'Delete identifier and data' }))
    expect(onRemove).toHaveBeenCalledWith('everything')
  })
})
