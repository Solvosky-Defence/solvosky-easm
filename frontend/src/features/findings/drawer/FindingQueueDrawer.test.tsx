import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { QueueFinding } from '../api'
import { FindingQueueDrawer } from './FindingQueueDrawer'

const state = vi.hoisted(() => ({
  assign: vi.fn(),
  status: vi.fn(),
  comment: vi.fn(),
}))

vi.mock('../api', () => ({
  useAssignFinding: () => ({ mutateAsync: state.assign, isPending: false }),
  useFindingAssignees: () => ({
    data: [
      { id: 'u1', name: 'Asha', role: 'Analyst' },
      { id: 'u2', name: 'Ravi', role: 'Org Admin' },
    ],
    isLoading: false,
  }),
}))

vi.mock('../../modules/findings-api', async (original) => ({
  ...(await original<typeof import('../../modules/findings-api')>()),
  useChangeFindingStatus: () => ({ mutateAsync: state.status, isPending: false }),
  useAddFindingComment: () => ({ mutateAsync: state.comment, isPending: false }),
  useFindingEvents: () => ({
    data: [
      { id: 'e1', kind: 'Created', to: 'Critical', at: '2026-12-10T06:00:00Z' },
      {
        id: 'e2',
        kind: 'Assigned',
        actorName: 'Ravi',
        text: 'Assigned to Asha',
        at: '2026-12-11T06:00:00Z',
      },
      {
        id: 'e3',
        kind: 'Comment',
        actorName: 'Asha',
        text: '<b>checking</b>',
        at: '2026-12-12T06:00:00Z',
      },
    ],
    isLoading: false,
    error: null,
  }),
}))

vi.mock('../../modules/FindingEvidence', () => ({
  FindingEvidence: () => <section>Evidence</section>,
}))

vi.mock('../../catalog/api', () => ({
  useModuleRegistry: () => ({
    data: [
      {
        code: 'surfacewatch',
        name: 'SurfaceWatch',
        routeKey: 'surface',
        subModules: [{ code: 'open-ports', name: 'Open Ports', routeKey: 'open-ports' }],
      },
    ],
  }),
}))

const finding: QueueFinding = {
  id: 'f1',
  reference: 'SW-OP-2612-0001',
  title: 'RDP open',
  note: 'tcp/3389',
  moduleCode: 'surfacewatch',
  moduleName: 'SurfaceWatch',
  subModuleCode: 'open-ports',
  subModuleName: 'Open Ports',
  severity: 'Critical',
  risk: 100,
  asset: 'vpn.bank.in',
  location: null,
  firstSeenAt: '2026-12-10T06:00:00Z',
  lastSeenAt: '2026-12-16T06:00:00Z',
  status: 'Open',
  assigneeId: null,
  assigneeName: null,
  comments: 1,
}

afterEach(() => {
  cleanup()
  state.assign.mockReset()
  state.status.mockReset()
  state.comment.mockReset()
})

function renderDrawer(
  rights: { status?: boolean; assign?: boolean; comment?: boolean },
  onClose = vi.fn(),
) {
  render(
    <MemoryRouter>
      <FindingQueueDrawer
        finding={finding}
        onClose={onClose}
        canChangeStatus={rights.status ?? false}
        canAssign={rights.assign ?? false}
        canComment={rights.comment ?? false}
      />
    </MemoryRouter>,
  )
  return onClose
}

describe('FindingQueueDrawer', () => {
  it('shows the summary, a link to the module page, the evidence and the timeline newest first', () => {
    renderDrawer({})

    const dialog = screen.getByRole('dialog', { name: 'RDP open' })
    expect(dialog.textContent).toContain('SW-OP-2612-0001')
    expect(
      screen.getByRole('link', { name: /SurfaceWatch › Open Ports/ }).getAttribute('href'),
    ).toBe('/app/m/surface/open-ports')
    expect(screen.getByText('vpn.bank.in')).toBeTruthy()
    expect(screen.getByText('Not located')).toBeTruthy()
    expect(screen.getByText('Evidence')).toBeTruthy()

    const entries = screen.getAllByRole('listitem').map((li) => li.textContent)
    expect(entries[0]).toContain('<b>checking</b>') // plain text, newest first
    expect(entries[1]).toContain('Assigned to Asha — Ravi')
    expect(entries[2]).toContain('Found by a scan')
    expect(screen.getByText(/advisory/)).toBeTruthy()
  })

  it('shows status and assignee as text without the permissions, and no comment box', () => {
    renderDrawer({})

    expect(screen.queryByRole('combobox')).toBeNull()
    expect(screen.getAllByText('Unassigned').length).toBeGreaterThan(0)
    expect(screen.queryByLabelText('Add a comment')).toBeNull()
  })

  it('changes the status, assigns and unassigns, and adds a comment', async () => {
    state.assign.mockResolvedValue(undefined)
    state.status.mockResolvedValue(undefined)
    state.comment.mockResolvedValue({})
    renderDrawer({ status: true, assign: true, comment: true })

    fireEvent.change(screen.getByLabelText('Status'), { target: { value: 'FalsePositive' } })
    await waitFor(() =>
      expect(state.status).toHaveBeenCalledWith({ id: 'f1', status: 'False Positive' }),
    )

    fireEvent.change(screen.getByLabelText('Assignee'), { target: { value: 'u1' } })
    await waitFor(() => expect(state.assign).toHaveBeenCalledWith({ id: 'f1', assigneeId: 'u1' }))
    fireEvent.change(screen.getByLabelText('Assignee'), { target: { value: '' } })
    await waitFor(() =>
      expect(state.assign).toHaveBeenLastCalledWith({ id: 'f1', assigneeId: null }),
    )

    fireEvent.change(screen.getByLabelText('Add a comment'), {
      target: { value: '  looking now  ' },
    })
    fireEvent.click(screen.getByRole('button', { name: 'Add comment' }))
    await waitFor(() =>
      expect(state.comment).toHaveBeenCalledWith({ id: 'f1', text: 'looking now' }),
    )
  })

  it('shows why an assignment failed', async () => {
    state.assign.mockRejectedValue(
      new Error('Choose an active Org Admin or Analyst of your organisation.'),
    )
    renderDrawer({ assign: true })

    fireEvent.change(screen.getByLabelText('Assignee'), { target: { value: 'u2' } })
    expect((await screen.findByRole('alert')).textContent).toBeTruthy()
  })

  it('closes with Escape', () => {
    const onClose = renderDrawer({})
    fireEvent.keyDown(window, { key: 'Escape' })
    expect(onClose).toHaveBeenCalledOnce()
  })
})
