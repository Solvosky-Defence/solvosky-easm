import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { ThemeContext } from '../app/theme/theme-context'
import { AuthContext } from '../features/auth/auth-context'
import type { ModuleDefinition } from '../features/catalog/api'
import type { Me } from '../features/workspace/api'
import { isAssetScopePath } from './asset-scope-nav'
import { isAuditLogPath } from './audit-log-nav'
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
    state.modules = [module('surfacewatch', 'Surface Intelligence')]
    renderLayout()

    expect(screen.getByText('Acme Payments')).toBeTruthy()
    expect(screen.getByText('acme.example.com · Free trial')).toBeTruthy()
    expect(screen.getByText('Surface Intelligence')).toBeTruthy()
    expect(screen.queryByText('Email Security')).toBeNull()

    fireEvent.click(screen.getByRole('button', { name: /^asset radar/i }))
    expect(screen.getByRole('link', { name: /watchlist/i }).getAttribute('href')).toBe(
      '/app/ops/watch-list',
    )
    expect(screen.getByRole('link', { name: /spidermap/i }).getAttribute('href')).toBe(
      '/app/ops/spider-map',
    )
    expect(screen.getByRole('link', { name: /settings/i })).toBeTruthy()
    expect(screen.queryByRole('link', { name: /^users/i })).toBeNull()
    expect(screen.queryByRole('link', { name: /power of attorney/i })).toBeNull()
    expect(screen.getByRole('link', { name: /^findings/i }).getAttribute('href')).toBe(
      '/app/findings',
    )
  })

  it('shows user management to an Org Admin', () => {
    state.me = me(['findings.view', 'watchlist.view', 'users.analyst.create', 'poa.upload'])
    state.modules = []
    renderLayout()

    expect(screen.getByRole('link', { name: /^users/i })).toBeTruthy()
    expect(screen.getByRole('link', { name: /power of attorney/i })).toBeTruthy()

    // Operations order: Users, Findings, Reports …
    const operations = screen
      .getAllByRole('link')
      .map((l) => l.textContent ?? '')
      .filter((t) => /^(Users|Findings|Power of Attorney)/.test(t))
    expect(operations).toEqual(['Users', 'Findings', 'Power of Attorney'])
  })

  it('shows Audit Log with Admin and User Activity right after Users, for Org Admins only', () => {
    state.me = me(['findings.view', 'users.analyst.create', 'users.manage'])
    state.modules = []
    renderLayout()

    const group = screen.getByRole('button', { name: /audit log/i })
    const users = screen.getByRole('link', { name: /^users/i })
    expect(users.compareDocumentPosition(group) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
    expect(
      group.compareDocumentPosition(screen.getByRole('link', { name: /^findings/i })) &
        Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy()

    fireEvent.click(group)
    expect(screen.getByRole('link', { name: /admin activity/i }).getAttribute('href')).toBe(
      '/app/ops/audit-log/admin',
    )
    expect(screen.getByRole('link', { name: /user activity/i }).getAttribute('href')).toBe(
      '/app/ops/audit-log/users',
    )

    cleanup()
    state.me = me(['findings.view', 'watchlist.view', 'audit.view'])
    renderLayout()
    expect(screen.queryByRole('button', { name: /audit log/i })).toBeNull()
  })

  it('hides Findings without the findings permission', () => {
    state.me = me(['watchlist.view'])
    state.modules = []
    renderLayout()

    expect(screen.queryByRole('link', { name: /^findings/i })).toBeNull()
  })

  it('shows only always-available pages until /me has loaded', () => {
    state.me = undefined
    state.modules = []
    renderLayout()

    expect(screen.getByText('Organisation workspace')).toBeTruthy()
    expect(screen.getByRole('link', { name: /settings/i })).toBeTruthy()
    expect(screen.queryByRole('button', { name: /^asset radar/i })).toBeNull()
  })

  it('knows which pages belong to AssetScope', () => {
    expect(isAssetScopePath('/app/ops/watch-list')).toBe(true)
    expect(isAssetScopePath('/app/ops/watch-list/123')).toBe(true)
    expect(isAssetScopePath('/app/ops/spider-map')).toBe(true)
    expect(isAssetScopePath('/app/ops/watch-listing')).toBe(false)
    expect(isAssetScopePath('/app/ops/users')).toBe(false)
    expect(isAuditLogPath('/app/ops/audit-log/users')).toBe(true)
    expect(isAuditLogPath('/app/ops/audit-logs')).toBe(false)
  })
})
