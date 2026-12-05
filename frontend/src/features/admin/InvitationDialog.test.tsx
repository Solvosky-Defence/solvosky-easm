import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { afterEach, beforeAll, describe, expect, it, vi } from 'vitest'
import { InvitationDialog } from './forms'
import type { Invitation } from './api'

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

// A made-up value for the test only – never a real credential.
const invitation: Invitation = {
  userId: 'u-1',
  reference: 'UR-2026-001',
  email: 'priya@example.com',
  temporaryPassword: 'TEST-ONLY-not-a-secret',
  expiresAt: '2026-12-01T06:30:00Z',
}

describe('InvitationDialog', () => {
  afterEach(() => cleanup())

  it('shows the temporary password once with a warning about the secure channel', () => {
    render(<InvitationDialog invitation={invitation} onClose={vi.fn()} />)

    expect(screen.getByText('TEST-ONLY-not-a-secret')).toBeTruthy()
    expect(screen.getByText(/shown only once/i)).toBeTruthy()
    expect(screen.getByText('priya@example.com · UR-2026-001')).toBeTruthy()
  })

  it('copies the password to the clipboard', async () => {
    const writeText = vi.fn().mockResolvedValue(undefined)
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true })
    render(<InvitationDialog invitation={invitation} onClose={vi.fn()} />)

    fireEvent.click(screen.getByRole('button', { name: /copy password/i }))

    expect(writeText).toHaveBeenCalledWith('TEST-ONLY-not-a-secret')
    await waitFor(() => expect(screen.getByRole('button', { name: /copied/i })).toBeTruthy())
  })

  it('closes with Done or the close button', () => {
    const onClose = vi.fn()
    render(<InvitationDialog invitation={invitation} onClose={onClose} />)

    fireEvent.click(screen.getByRole('button', { name: 'Done' }))
    fireEvent.click(screen.getByRole('button', { name: 'Close' }))
    expect(onClose).toHaveBeenCalledTimes(2)
  })

  it('with e-mail delivery on, confirms the e-mail and shows no password', () => {
    render(
      <InvitationDialog
        invitation={{ userId: 'u-2', email: 'mail@example.com', emailQueued: true }}
        onClose={vi.fn()}
      />,
    )

    expect(screen.getByText('Invitation e-mail on its way')).toBeTruthy()
    expect(screen.queryByText(/temporary password$/i)).toBeNull()
    expect(screen.queryByRole('button', { name: /copy password/i })).toBeNull()
    expect(screen.getAllByText('mail@example.com').length).toBeGreaterThan(0)
  })

  it('does not put the password in the page title or any attribute', () => {
    render(<InvitationDialog invitation={invitation} onClose={vi.fn()} />)

    expect(document.title).not.toContain('TEST-ONLY')
    const attributes = Array.from(document.querySelectorAll('*')).flatMap((el) =>
      Array.from(el.attributes).map((a) => a.value),
    )
    expect(attributes.some((value) => value.includes('TEST-ONLY'))).toBe(false)
  })
})
