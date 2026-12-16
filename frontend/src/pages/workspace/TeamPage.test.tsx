import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { afterEach, beforeAll, describe, expect, it, vi } from 'vitest'
import type { ListParams } from '../../features/admin/api'
import type { TeamMember } from '../../features/workspace/team-api'
import { TeamPage } from './TeamPage'

const state = vi.hoisted(() => ({
  permissions: ['users.manage', 'users.analyst.create'] as string[],
  suspend: vi.fn(),
  resend: vi.fn(),
  params: [] as ListParams[],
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
  useMe: () => ({
    data: {
      permissions: state.permissions,
      modules: [],
      user: {},
      organization: { name: 'Bank of Test' },
    },
  }),
}))

vi.mock('../../features/workspace/team-api', () => ({
  useTeamSummary: () => ({
    data: { total: 3, orgAdmins: 2, analysts: 1, pending: 1, active: 2, suspended: 0 },
    isLoading: false,
  }),
  useTeamActivity: () => ({
    data: {
      items: [
        {
          id: 'a1',
          occurredAt: '2026-12-16T06:00:00Z',
          action: 'user.suspended',
          summary: 'User suspended: ana@example.com',
          actorName: 'Me Admin',
        },
      ],
      totalCount: 1,
    },
    isLoading: false,
    isFetching: false,
    error: null,
    refetch: vi.fn(),
  }),
  useTeam: (params: ListParams) => {
    state.params.push(params)
    return {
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
    }
  },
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
  state.params.length = 0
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
    expect(screen.getAllByRole('button', { name: /^Actions for/ })).toHaveLength(1)

    fireEvent.click(screen.getByRole('button', { name: 'Actions for Ana Analyst' }))
    expect(screen.getAllByRole('menuitem', { name: 'Suspend' })).toHaveLength(1)
    expect(screen.getAllByRole('menuitem', { name: 'Resend invitation' })).toHaveLength(1)
  })

  it('asks before suspending and resends invitations for pending Analysts', () => {
    renderPage()

    fireEvent.click(screen.getByRole('button', { name: 'Actions for Ana Analyst' }))
    fireEvent.click(screen.getByRole('menuitem', { name: 'Resend invitation' }))
    expect(state.resend).toHaveBeenCalledWith('analyst', expect.anything())

    fireEvent.click(screen.getByRole('menuitem', { name: 'Suspend' }))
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

  it('shows the counters, avatars and joined date, with two roles only and no Viewer', () => {
    renderPage()

    expect(screen.getByText('Manage access and roles for Bank of Test.')).toBeTruthy()
    const cards = screen.getByLabelText('Team summary')
    expect(cards.textContent).toContain('Total members3')
    expect(cards.textContent).toContain('Org Admins2')
    expect(cards.textContent).toContain('Pending invitations1')
    expect(screen.getByText('AA')).toBeTruthy() // Ana Analyst
    expect(screen.getAllByText('Joined').length).toBeGreaterThan(0)

    const roles = screen.getByRole('group', { name: 'Filter by role' })
    expect([...roles.querySelectorAll('button')].map((b) => b.textContent)).toEqual([
      'All roles',
      'Org Admin',
      'Analyst',
    ])
    expect(screen.queryByText(/viewer/i)).toBeNull()

    fireEvent.click(screen.getByRole('button', { name: 'Analyst', pressed: false }))
    expect(state.params.at(-1)).toMatchObject({ role: 'Analyst' })
  })

  it('has Members and Activity tabs only, and shows changes to users', () => {
    renderPage()

    expect(screen.getAllByRole('tab').map((t) => t.textContent)).toEqual(['Members', 'Activity'])
    expect(screen.queryByRole('tab', { name: /tickets/i })).toBeNull()

    fireEvent.click(screen.getByRole('tab', { name: 'Activity' }))
    expect(screen.getByRole('tab', { name: 'Activity', selected: true })).toBeTruthy()
    expect(screen.getByText('Suspended')).toBeTruthy()
    expect(screen.getByText('User suspended: ana@example.com')).toBeTruthy()
    expect(screen.queryByLabelText('Team summary')).toBeNull()
  })
})
