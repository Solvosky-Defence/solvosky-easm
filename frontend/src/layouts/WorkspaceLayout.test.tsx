import { cleanup, render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { ThemeContext } from '../app/theme/theme-context'
import { AuthContext } from '../features/auth/auth-context'
import type { ModuleDefinition } from '../features/catalog/api'
import type { Me } from '../features/workspace/api'
import { WorkspaceLayout } from './WorkspaceLayout'

const state: { me?: Me; modules?: ModuleDefinition[] } = {}

vi.mock('../features/workspace/api', () => ({
  useMe: () => ({ data: state.me }),
  useWorkspaceModules: () => ({ data: state.modules, isPending: false, error: null }),
}))

const module = (code: string, name: string): ModuleDefinition => ({
  code,
  name,
  iconKey: code,
  routeKey: code,
  status: 'Active',
  displayOrder: 1,
  subModules: [],
})

const me = (permissions: string[]): Me => ({
  user: { id: 'u-1', displayName: 'Ana', email: 'ana@example.com', role: 'Analyst' },
  organization: {
    id: 'org-1',
    name: 'Acme Payments',
    rootDomain: 'acme.example.com',
    plan: 'Starter',
    subscriptionStatus: 'Trial',
    startsOn: '2026-11-01',
    endsOn: '2026-11-16',
    scanningEnabled: true,
  },
  modules: ['assetscope'],
  permissions,
})

function renderLayout() {
  render(
    <AuthContext.Provider
      value={{
        state: {
          status: 'signedIn',
          user: { ...me([]).user, organizationId: 'org-1', surface: 'Customer' },
        },
        completeSignIn: vi.fn(),
        signOut: vi.fn(),
      }}
    >
      <ThemeContext.Provider
        value={{ preference: 'light', resolved: 'light', setPreference: vi.fn() }}
      >
        <MemoryRouter initialEntries={['/app']}>
          <WorkspaceLayout />
        </MemoryRouter>
      </ThemeContext.Provider>
    </AuthContext.Provider>,
  )
}

describe('WorkspaceLayout', () => {
  afterEach(() => cleanup())

  it('shows the organisation, its subscribed modules only, and pages allowed for the role', () => {
    state.me = me(['findings.view', 'watchlist.view', 'audit.view'])
    state.modules = [module('assetscope', 'AssetScope')]
    renderLayout()

    expect(screen.getByText('Acme Payments')).toBeTruthy()
    expect(screen.getByText('acme.example.com · Free trial')).toBeTruthy()
    expect(screen.getByText('AssetScope')).toBeTruthy()
    expect(screen.queryByText('Email Security')).toBeNull()

    expect(screen.getByRole('link', { name: /watch list/i })).toBeTruthy()
    expect(screen.getByRole('link', { name: /audit log/i })).toBeTruthy()
    expect(screen.getByRole('link', { name: /settings/i })).toBeTruthy()
    expect(screen.queryByRole('link', { name: /^users/i })).toBeNull()
    expect(screen.queryByRole('link', { name: /power of attorney/i })).toBeNull()
  })

  it('shows user management to an Org Admin', () => {
    state.me = me(['findings.view', 'watchlist.view', 'users.analyst.create', 'poa.upload'])
    state.modules = []
    renderLayout()

    expect(screen.getByRole('link', { name: /^users/i })).toBeTruthy()
    expect(screen.getByRole('link', { name: /power of attorney/i })).toBeTruthy()
  })

  it('shows only always-available pages until /me has loaded', () => {
    state.me = undefined
    state.modules = []
    renderLayout()

    expect(screen.getByText('Organisation workspace')).toBeTruthy()
    expect(screen.getByRole('link', { name: /settings/i })).toBeTruthy()
    expect(screen.queryByRole('link', { name: /watch list/i })).toBeNull()
  })
})
