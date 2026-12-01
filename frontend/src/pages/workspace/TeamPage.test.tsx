import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { afterEach, beforeAll, describe, expect, it, vi } from 'vitest'
import type { TeamMember } from '../../features/workspace/team-api'
import { TeamPage } from './TeamPage'

const state = vi.hoisted(() => ({
  permissions: ['users.manage', 'users.analyst.create'] as string[],
  suspend: vi.fn(),
  resend: vi.fn(),
}))

const member = (overrides: Partial<TeamMember>): TeamMember => ({
  id: 'u-1',
  name: 'Org Admin',
  email: 'admin@example.com',
  role: 'OrgAdmin',
  status: 'Active',
  invitationCount: 1,
  mfaEnabled: true,
  createdAt: '2026-11-30T06:00:00Z',
  isSelf: false,
  canManage: false,
  ...overrides,
})

vi.mock('../../features/workspace/api', () => ({
  useMe: () => ({ data: { permissions: state.permissions, modules: [], user: {} } }),
}))

vi.mock('../../features/workspace/team-api', () => ({
  useTeam: () => ({
    data: {
      items: [
        member({ id: 'self', name: 'Me Admin', isSelf: true }),
        member({ id: 'other-admin', name: 'Other Admin' }),
        member({
          id: 'analyst',
          name: 'Ana Analyst',
          email: 'ana@example.com',
          role: 'Analyst',
          status: 'PendingInvitation',
          canManage: true,
        }),
      ],
      page: 1,
      pageSize: 25,
      totalCount: 3,
    },
    isLoading: false,
    isFetching: false,
    error: null,
    refetch: vi.fn(),
  }),
  useInviteAnalyst: () => ({ mutate: vi.fn(), isPending: false }),
  useRenameMember: () => ({ mutate: vi.fn(), isPending: false }),
  useResendMemberInvitation: () => ({ mutate: state.resend }),
  useSetMemberSuspended: () => ({ mutate: state.suspend }),
}))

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

afterEach(() => {
  cleanup()
  vi.clearAllMocks()
})

function renderPage() {
  render(
    <MemoryRouter>
      <TeamPage />
    </MemoryRouter>,
  )
}

describe('TeamPage', () => {
  it('offers actions only for Analysts, never for the own or other Org Admin accounts', () => {
    renderPage()

    expect(screen.getByText('Your account')).toBeTruthy()
    expect(screen.getByText('Managed by SolvoSky')).toBeTruthy()
    expect(screen.getAllByRole('button', { name: 'Suspend' })).toHaveLength(1)
    expect(screen.getAllByRole('button', { name: 'Resend invitation' })).toHaveLength(1)
  })

  it('asks before suspending and resends invitations for pending Analysts', () => {
    renderPage()

    fireEvent.click(screen.getByRole('button', { name: 'Resend invitation' }))
    expect(state.resend).toHaveBeenCalledWith('analyst', expect.anything())

    fireEvent.click(screen.getByRole('button', { name: 'Suspend' }))
    expect(state.suspend).not.toHaveBeenCalled()
    expect(screen.getByText('Suspend Analyst?')).toBeTruthy()
  })

  it('shows "Invite Analyst" only with the permission', () => {
    renderPage()
    expect(screen.getByRole('button', { name: /invite analyst/i })).toBeTruthy()
    cleanup()

    state.permissions = ['users.manage']
    renderPage()
    expect(screen.queryByRole('button', { name: /invite analyst/i })).toBeNull()
    state.permissions = ['users.manage', 'users.analyst.create']
  })
})
