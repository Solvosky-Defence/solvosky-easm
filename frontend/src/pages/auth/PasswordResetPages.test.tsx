import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { useEffect } from 'react'
import type { ReactNode } from 'react'
import { MemoryRouter } from 'react-router'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../lib/api/errors'
import { ForgotPasswordPage, ResetPasswordPage } from './PasswordResetPages'

const api = vi.hoisted(() => ({
  requestPasswordReset: vi.fn(),
  resetPassword: vi.fn(),
}))
vi.mock('../../features/auth/api', () => api)

// The real widget loads Cloudflare's script; here it hands out a token at once.
vi.mock('../../features/auth/Turnstile', () => ({
  Turnstile: ({ onToken }: { onToken: (token: string) => void }) => {
    useEffect(() => onToken('captcha-ok'), [onToken])
    return null
  },
}))

function renderPage(page: ReactNode) {
  render(<MemoryRouter>{page}</MemoryRouter>)
}

afterEach(() => {
  cleanup()
  vi.clearAllMocks()
  window.history.replaceState(null, '', '/')
})

describe('ForgotPasswordPage', () => {
  it('sends the email with the CAPTCHA token and shows the generic answer', async () => {
    api.requestPasswordReset.mockResolvedValue(
      'If an active account uses this address, we sent a link.',
    )
    renderPage(<ForgotPasswordPage />)

    fireEvent.change(screen.getByPlaceholderText('Email address'), {
      target: { value: ' ana@example.com ' },
    })
    fireEvent.click(screen.getByRole('button', { name: /send reset link/i }))

    expect(await screen.findByText('Check your inbox')).toBeTruthy()
    expect(api.requestPasswordReset).toHaveBeenCalledWith({
      email: 'ana@example.com',
      captchaToken: 'captcha-ok',
    })
    expect(screen.getByText(/we sent a link/i)).toBeTruthy()
  })
})

describe('ResetPasswordPage', () => {
  const token = 'test-only-reset-link-value-0000000000' // gitleaks:allow – made-up test value

  it('without a token in the link, offers a new link', () => {
    renderPage(<ResetPasswordPage />)
    expect(screen.getByText('This link no longer works')).toBeTruthy()
    expect(screen.getByRole('link', { name: /request a new link/i })).toBeTruthy()
  })

  it('removes the token from the address bar and resets the password', async () => {
    window.history.replaceState(null, '', `/reset-password#token=${token}`)
    api.resetPassword.mockResolvedValue(undefined)
    renderPage(<ResetPasswordPage />)

    expect(window.location.hash).toBe('')
    const [password, confirm] = screen.getAllByDisplayValue('')
    fireEvent.change(password, { target: { value: 'violet harbour lamp 93' } })
    fireEvent.change(confirm, { target: { value: 'violet harbour lamp 93' } })
    fireEvent.click(screen.getByRole('button', { name: /save new password/i }))

    expect(await screen.findByText('Password changed')).toBeTruthy()
    expect(api.resetPassword).toHaveBeenCalledWith({ token, newPassword: 'violet harbour lamp 93' })
  })

  it('keeps the save button off until the passwords are long enough and match', () => {
    window.history.replaceState(null, '', `/reset-password#token=${token}`)
    renderPage(<ResetPasswordPage />)

    const [password, confirm] = screen.getAllByDisplayValue('')
    const save = screen.getByRole('button', { name: /save new password/i }) as HTMLButtonElement
    fireEvent.change(password, { target: { value: 'short' } })
    fireEvent.change(confirm, { target: { value: 'short' } })
    expect(save.disabled).toBe(true)

    fireEvent.change(password, { target: { value: 'violet harbour lamp 93' } })
    fireEvent.change(confirm, { target: { value: 'violet harbour lamp 94' } })
    expect(save.disabled).toBe(true)
    expect(screen.getByText('The passwords do not match.')).toBeTruthy()
  })

  it('shows "link no longer works" when the API rejects the link', async () => {
    window.history.replaceState(null, '', `/reset-password#token=${token}`)
    api.resetPassword.mockRejectedValue(
      new ApiError({ status: 422, code: 'reset_link_invalid', title: 'Reset link not valid' }),
    )
    renderPage(<ResetPasswordPage />)

    const [password, confirm] = screen.getAllByDisplayValue('')
    fireEvent.change(password, { target: { value: 'violet harbour lamp 93' } })
    fireEvent.change(confirm, { target: { value: 'violet harbour lamp 93' } })
    fireEvent.click(screen.getByRole('button', { name: /save new password/i }))

    await waitFor(() => expect(screen.getByText('This link no longer works')).toBeTruthy())
  })
})
