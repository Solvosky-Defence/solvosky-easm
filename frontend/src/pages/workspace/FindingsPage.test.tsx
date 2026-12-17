import { cleanup, fireEvent, render, screen, within } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { ListParams } from '../../features/admin/api'
import type { QueueFinding } from '../../features/findings/api'
import { FindingsPage } from './FindingsPage'

const state = vi.hoisted(() => ({
  permissions: ['findings.view', 'reports.generate'] as string[],
  params: [] as ListParams[],
}))

const finding = (overrides: Partial<QueueFinding>): QueueFinding => ({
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
  location: 'Mumbai, India',
  firstSeenAt: '2026-12-10T06:00:00Z',
  lastSeenAt: '2026-12-16T06:00:00Z',
  status: 'Open',
  assigneeId: null,
  assigneeName: null,
  comments: 2,
  ...overrides,
})

vi.mock('../../features/workspace/api', () => ({
  useMe: () => ({ data: { permissions: state.permissions, modules: [], user: {} } }),
}))

vi.mock('../../features/findings/api', () => ({
  FINDINGS_EXPORT_URL: '/findings/export',
  useFindingQueue: (params: ListParams) => {
    state.params.push(params)
    return {
      data: {
        items: [
          finding({}),
          finding({
            id: 'f2',
            reference: 'AS-WH-2612-0002',
            title: 'bank.in',
            severity: 'Low',
            risk: 0,
            status: 'Fixed',
            assigneeId: 'u1',
            assigneeName: 'Asha',
            location: null,
            comments: 0,
          }),
        ],
        page: 1,
        pageSize: 25,
        totalCount: 2,
        totalPages: 1,
      },
      isLoading: false,
      isFetching: false,
      error: null,
      refetch: vi.fn(),
    }
  },
  useFindingQueueSummary: () => ({
    data: {
      open: { critical: 1, high: 4, medium: 0, low: 2, total: 7 },
      assignedToMe: 3,
      unassigned: 5,
      modules: [
        {
          code: 'surfacewatch',
          name: 'SurfaceWatch',
          open: 7,
          subModules: [{ code: 'open-ports', name: 'Open Ports' }],
        },
      ],
    },
  }),
  useFindingAssignees: () => ({ data: [{ id: 'u1', name: 'Asha', role: 'Analyst' }] }),
}))

const bulk = vi.hoisted(() => ({ mutate: vi.fn(), download: vi.fn() }))

vi.mock('../../features/modules/bulk-api', () => ({
  useBulkFindingStatus: () => ({ mutate: bulk.mutate, isPending: false }),
  downloadSelectedFindings: bulk.download,
}))

// The drawer has its own tests; here it only shows which finding is open.
vi.mock('../../features/findings/drawer/FindingQueueDrawer', () => ({
  FindingQueueDrawer: ({
    finding,
    canAssign,
  }: {
    finding: QueueFinding | null
    canAssign: boolean
  }) =>
    finding ? (
      <div role="dialog" aria-label="Investigation">
        {finding.reference} {canAssign ? 'can assign' : 'read only'}
      </div>
    ) : null,
}))

afterEach(() => {
  cleanup()
  state.permissions = ['findings.view', 'reports.generate']
  state.params.length = 0
})

function renderPage(url = '/app/findings') {
  render(
    <MemoryRouter initialEntries={[url]}>
      <FindingsPage />
    </MemoryRouter>,
  )
}

describe('FindingsPage', () => {
  it('shows open findings per severity, the quick filters and every column', () => {
    renderPage()

    expect(screen.getByRole('heading', { name: 'Findings' })).toBeTruthy()
    const cards = screen.getByLabelText('Open findings by severity')
    expect(within(cards).getByRole('button', { name: /High\s*4/ })).toBeTruthy()
    expect(screen.getByRole('button', { name: /Assigned to me · 3 open/ })).toBeTruthy()
    expect(screen.getByRole('button', { name: /Unassigned · 5 open/ })).toBeTruthy()

    for (const header of [
      'Alert ID',
      'Finding',
      'Module',
      'Severity',
      'Risk',
      'Asset / Indicator',
      'Location',
      'Last seen',
      'Status',
      'Assignee',
    ]) {
      expect(screen.getAllByText(header).length).toBeGreaterThan(0)
    }
    expect(screen.getByText('RDP open')).toBeTruthy()
    expect(screen.getByText('Mumbai, India')).toBeTruthy()
    expect(screen.getAllByText('Fixed').length).toBeGreaterThan(0)
    expect(screen.getAllByText('Asha').length).toBeGreaterThan(0)
    expect(screen.getByTitle('Only open findings carry risk')).toBeTruthy()
  })

  it('reads the filters from the URL and sends them to the API', () => {
    renderPage('/app/findings?severity=High&assignee=me&days=7&search=rdp&ignored=1')

    expect(state.params.at(-1)).toMatchObject({
      severity: 'High',
      assignee: 'me',
      days: '7',
      search: 'rdp',
    })
    expect(state.params.at(-1)).not.toHaveProperty('ignored')
    expect(screen.getByRole('button', { name: /Assigned to me/, pressed: true })).toBeTruthy()
  })

  it('filters by a severity card and by the quick filters, and back', () => {
    renderPage()

    fireEvent.click(screen.getByRole('button', { name: /Critical\s*1/ }))
    expect(state.params.at(-1)).toMatchObject({ severity: 'Critical' })

    fireEvent.click(screen.getByRole('button', { name: /Unassigned · 5 open/ }))
    expect(state.params.at(-1)).toMatchObject({ assignee: 'none' })
    fireEvent.click(screen.getByRole('button', { name: /Unassigned · 5 open/ }))
    expect(state.params.at(-1)).not.toHaveProperty('assignee')
  })

  it('opens the investigation drawer from the Alert ID or the eye button', () => {
    renderPage()

    fireEvent.click(screen.getByRole('button', { name: 'SW-OP-2612-0001' }))
    expect(screen.getByRole('dialog', { name: 'Investigation' }).textContent).toContain(
      'SW-OP-2612-0001 read only',
    )

    fireEvent.click(screen.getByRole('button', { name: 'Investigate AS-WH-2612-0002' }))
    expect(screen.getByRole('dialog', { name: 'Investigation' }).textContent).toContain(
      'AS-WH-2612-0002',
    )
  })

  it('offers the export and assignment only with their permissions', () => {
    renderPage()
    expect(screen.getByRole('button', { name: 'Export CSV' })).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Export PDF' })).toBeTruthy()

    cleanup()
    state.permissions = ['findings.view', 'findings.assign']
    renderPage()
    expect(screen.queryByRole('button', { name: 'Export CSV' })).toBeNull()
    fireEvent.click(screen.getByRole('button', { name: 'SW-OP-2612-0001' }))
    expect(screen.getByRole('dialog', { name: 'Investigation' }).textContent).toContain(
      'can assign',
    )
  })

  it('ticks findings and offers the bulk status change and CSV / PDF report of just those', () => {
    state.permissions = ['findings.view', 'reports.generate', 'findings.status.change']
    renderPage()
    expect(screen.queryByRole('button', { name: /Bulk actions/ })).toBeNull()

    fireEvent.click(screen.getByRole('checkbox', { name: 'Tick row 1' }))
    fireEvent.click(screen.getByRole('button', { name: /Bulk actions \(1\)/ }))
    expect(screen.getByRole('menuitem', { name: 'False Positive' })).toBeTruthy()
    fireEvent.click(screen.getByRole('menuitem', { name: 'Download report (PDF)' }))
    expect(bulk.download).toHaveBeenCalledWith('/findings/export', ['f1'], 'pdf')
  })

  it('has no tick boxes without the status or export permission', () => {
    state.permissions = ['findings.view']
    renderPage()
    expect(screen.queryByRole('checkbox', { name: /^Tick/ })).toBeNull()
  })
})
