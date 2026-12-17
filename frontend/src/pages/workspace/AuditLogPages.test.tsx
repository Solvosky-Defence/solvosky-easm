import { cleanup, render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { AdminActivityPage, UserActivityPage } from './AuditLogPages'

const state = vi.hoisted(() => ({ permissions: ['users.manage'] as string[] }))

vi.mock('../../features/workspace/api', () => ({
  useMe: () => ({ data: { permissions: state.permissions, modules: [], user: {} } }),
}))

// The log has its own tests; here it only shows which part and whether export is offered.
vi.mock('../../features/team/activity/ActivityLog', () => ({
  ActivityLog: ({ scope, canExport }: { scope: string; canExport: boolean }) => (
    <section aria-label="Activity log">{`${scope} ${canExport ? 'export' : 'no export'}`}</section>
  ),
}))

afterEach(() => {
  cleanup()
  state.permissions = ['users.manage']
})

function renderPage(page: 'admin' | 'users') {
  render(
    <MemoryRouter>{page === 'admin' ? <AdminActivityPage /> : <UserActivityPage />}</MemoryRouter>,
  )
}

describe('Audit Log pages', () => {
  it('shows Admin Activity under Audit Log', () => {
    renderPage('admin')
    expect(screen.getByRole('heading', { name: 'Admin Activity' })).toBeTruthy()
    expect(screen.getByRole('navigation', { name: 'Breadcrumb' }).textContent).toContain(
      'Audit Log',
    )
    expect(screen.getByLabelText('Activity log').textContent).toBe('admins no export')
  })

  it('shows User Activity, with export only with the permission', () => {
    state.permissions = ['users.manage', 'reports.generate']
    renderPage('users')
    expect(screen.getByRole('heading', { name: 'User Activity' })).toBeTruthy()
    expect(screen.getByLabelText('Activity log').textContent).toBe('users export')
  })
})
