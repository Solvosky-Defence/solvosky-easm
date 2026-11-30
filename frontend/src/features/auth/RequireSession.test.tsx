import { cleanup, render, screen } from '@testing-library/react'
import { MemoryRouter, Route, Routes, useLocation } from 'react-router'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { RequireSession } from './RequireSession'
import { AuthContext } from './auth-context'
import type { AuthState } from './auth-context'
import type { SignedInUser } from './api'

const superAdmin: SignedInUser = {
  id: 'u-1',
  displayName: 'Root',
  email: 'root@example.com',
  role: 'SuperAdmin',
  surface: 'CPanel',
}
const analyst: SignedInUser = {
  id: 'u-2',
  displayName: 'Ana',
  email: 'ana@example.com',
  role: 'Analyst',
  organizationId: 'org-1',
  surface: 'Customer',
}

function LoginProbe({ name }: { name: string }) {
  const location = useLocation()
  const from = (location.state as { from?: string } | null)?.from
  return <p>{`${name} page${from ? ` from ${from}` : ''}`}</p>
}

function renderAt(path: string, area: 'admin' | 'workspace', state: AuthState) {
  render(
    <AuthContext.Provider value={{ state, completeSignIn: vi.fn(), signOut: vi.fn() }}>
      <MemoryRouter initialEntries={[path]}>
        <Routes>
          <Route path="/login" element={<LoginProbe name="Customer login" />} />
          <Route path="/admin/login" element={<LoginProbe name="CPanel login" />} />
          <Route path="/app" element={<p>Workspace home</p>} />
          <Route
            path="/admin/*"
            element={
              <RequireSession area="admin">
                <p>CPanel content</p>
              </RequireSession>
            }
          />
          <Route
            path="/app/*"
            element={
              <RequireSession area={area}>
                <p>Workspace content</p>
              </RequireSession>
            }
          />
        </Routes>
      </MemoryRouter>
    </AuthContext.Provider>,
  )
}

describe('RequireSession', () => {
  afterEach(() => cleanup())

  it('waits while the session is being restored', () => {
    renderAt('/admin/organizations', 'admin', { status: 'loading' })

    expect(screen.getByText('Checking your session…')).toBeTruthy()
    expect(screen.queryByText('CPanel content')).toBeNull()
  })

  it('sends signed-out visitors to the CPanel login and remembers where they were going', () => {
    renderAt('/admin/organizations', 'admin', { status: 'signedOut' })

    expect(screen.getByText('CPanel login page from /admin/organizations')).toBeTruthy()
    expect(screen.queryByText('CPanel content')).toBeNull()
  })

  it('sends signed-out visitors of the workspace to the customer login', () => {
    renderAt('/app/assets', 'workspace', { status: 'signedOut' })

    expect(screen.getByText('Customer login page from /app/assets')).toBeTruthy()
  })

  it('keeps customer sessions out of the CPanel', () => {
    renderAt('/admin/organizations', 'admin', { status: 'signedIn', user: analyst })

    expect(screen.getByText('Workspace home')).toBeTruthy()
    expect(screen.queryByText('CPanel content')).toBeNull()
  })

  it('opens the CPanel for a CPanel session', () => {
    renderAt('/admin/organizations', 'admin', { status: 'signedIn', user: superAdmin })

    expect(screen.getByText('CPanel content')).toBeTruthy()
  })

  it('opens the workspace for a customer session', () => {
    renderAt('/app/assets', 'workspace', { status: 'signedIn', user: analyst })

    expect(screen.getByText('Workspace content')).toBeTruthy()
  })
})
