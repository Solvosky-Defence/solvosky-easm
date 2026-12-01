import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { afterEach, beforeAll, describe, expect, it, vi } from 'vitest'
import { ResetMfaDialog } from './forms'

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

afterEach(() => cleanup())

function renderDialog(onSubmit = vi.fn()) {
  render(
    <ResetMfaDialog
      user={{ name: 'Ana Analyst', email: 'ana@example.com' }}
      busy={false}
      error={null}
      onSubmit={onSubmit}
      onClose={vi.fn()}
    />,
  )
  return onSubmit
}

describe('ResetMfaDialog', () => {
  it('warns about identity checks and asks for the administrator’s own code', () => {
    const onSubmit = renderDialog()

    expect(screen.getByText(/confirming the person's identity/i)).toBeTruthy()
    fireEvent.change(screen.getByLabelText(/your authenticator code/i), {
      target: { value: '12 34' },
    })
    fireEvent.click(screen.getByRole('button', { name: /reset authenticator/i }))
    expect(onSubmit).not.toHaveBeenCalled()
    expect(screen.getByText(/enter the 6-digit code/i)).toBeTruthy()

    fireEvent.change(screen.getByLabelText(/your authenticator code/i), {
      target: { value: '123 456' },
    })
    fireEvent.click(screen.getByRole('button', { name: /reset authenticator/i }))
    expect(onSubmit).toHaveBeenCalledWith({ code: '123456' })
  })

  it('accepts the password only when the administrator switches to it', () => {
    const onSubmit = renderDialog()

    fireEvent.click(screen.getByRole('button', { name: /no authenticator set up/i }))
    fireEvent.change(screen.getByLabelText(/your password/i), { target: { value: 'my-password' } })
    fireEvent.click(screen.getByRole('button', { name: /reset authenticator/i }))
    expect(onSubmit).toHaveBeenCalledWith({ password: 'my-password' })
  })
})
