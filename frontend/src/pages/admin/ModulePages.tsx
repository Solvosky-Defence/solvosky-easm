import { Download, History, Pause, Play, Plus, RefreshCw, SlidersHorizontal } from 'lucide-react'
import { useState } from 'react'
import { useNavigate } from 'react-router'
import { AdminTable } from '../../features/admin/AdminTable'
import type { AdminColumn } from '../../features/admin/AdminTable'
import {
  TAKEDOWN_STATUS_LABELS,
  useOrganization,
  useOrganizations,
  useSetSubscriptionPaused,
  useTakedowns,
} from '../../features/admin/api'
import type {
  Invitation,
  OrganizationListItem,
  Takedown,
  TakedownStatus,
} from '../../features/admin/api'
import {
  DISPLAY_STATUSES,
  PLANS,
  PLAN_DEFAULTS,
  apiMessage,
  csvCell,
  formatDate,
  remainingLabel,
} from '../../features/admin/format'
import {
  FileTakedownForm,
  IdentifierForm,
  InvitationDialog,
  SubscriptionForm,
  TakedownDialog,
  UserForm,
} from '../../features/admin/forms'
import {
  ActionError,
  ActivityTable,
  IdentifiersTable,
  UsersTable,
} from '../../features/admin/tables'
import {
  AdminHeading,
  IconButton,
  OrgCell,
  PlanPill,
  RowButton,
  Stacked,
  StatusBadge,
} from '../../features/admin/ui'
import { useOrganizationFilter } from '../../features/admin/org-filter'
import { useTableState } from '../../features/admin/use-table-state'

// CPanel module pages (SRS 4.3–4.7), served by the admin API.

export function UsersPage() {
  const [adding, setAdding] = useState(false)
  const [invitation, setInvitation] = useState<Invitation | null>(null)
  return (
    <>
      <AdminHeading
        title="Users & access"
        description="Org Admins and Analysts of every organization: invitations, roles and suspension."
        actions={
          <RowButton
            tone="primary"
            className="h-10 px-5 text-[13px]"
            onClick={() => setAdding(true)}
          >
            <Plus className="size-4" aria-hidden="true" /> Add user
          </RowButton>
        }
      />
      <UsersTable />
      {adding && <UserForm onClose={() => setAdding(false)} onInvited={setInvitation} />}
      {invitation && (
        <InvitationDialog invitation={invitation} onClose={() => setInvitation(null)} />
      )}
    </>
  )
}

export function IdentifiersPage() {
  const [adding, setAdding] = useState(false)
  return (
    <>
      <AdminHeading
        title="Asset identifiers"
        description="Domains, IP addresses, apps, keywords and other identifiers of every organization. They are verified automatically when added; Pending ones also belong to another organization and need an ownership check."
        actions={
          <RowButton
            tone="primary"
            className="h-10 px-5 text-[13px]"
            onClick={() => setAdding(true)}
          >
            <Plus className="size-4" aria-hidden="true" /> Add identifiers
          </RowButton>
        }
      />
      <IdentifiersTable />
      {adding && <IdentifierForm onClose={() => setAdding(false)} />}
    </>
  )
}

function RemainingBadge({ days }: { days: number }) {
  const tone =
    days < 0
      ? 'border-critical/30 bg-critical/12 text-critical'
      : days <= 30
        ? 'border-amber/30 bg-amber/12 text-amber'
        : 'border-emerald/30 bg-emerald/12 text-emerald'
  return <StatusBadge status={remainingLabel(days)} className={tone} />
}

/** Loads the full organization before opening the subscription form (it needs modules and the term). */
function SubscriptionDialog({
  id,
  renewal,
  onClose,
}: {
  id: string
  renewal: boolean
  onClose: () => void
}) {
  const { data } = useOrganization(id)
  return data ? <SubscriptionForm org={data} renewal={renewal} onClose={onClose} /> : null
}

export function SubscriptionsPage() {
  const table = useTableState({ sort: 'endsOn' })
  const { data, isLoading, isFetching, error, refetch } = useOrganizations(table.params)
  const pause = useSetSubscriptionPaused()
  const navigate = useNavigate()
  const [dialog, setDialog] = useState<{ id: string; renewal: boolean } | null>(null)
  const [actionError, setActionError] = useState<string | null>(null)

  const columns: AdminColumn<OrganizationListItem>[] = [
    {
      key: 'id',
      header: 'Org ID',
      render: (o) => <span className="font-mono text-[12px]">{o.reference ?? '—'}</span>,
    },
    {
      key: 'org',
      header: 'Organization',
      hideable: false,
      render: (o) => <OrgCell name={o.name} detail={`${o.moduleCount} enabled modules`} />,
    },
    {
      key: 'plan',
      header: 'Plan / modules',
      render: (o) => (
        <Stacked
          main={o.plan}
          sub={`${o.moduleCount} modules · ${o.usage.identifiers} / ${o.allowances.identifiers} identifiers`}
        />
      ),
    },
    { key: 'onboarded', header: 'Onboarded', render: (o) => formatDate(o.onboardedOn) },
    { key: 'expiry', header: 'Expiry date', render: (o) => formatDate(o.endsOn) },
    {
      key: 'remaining',
      header: 'Remaining days',
      render: (o) => <RemainingBadge days={o.daysRemaining} />,
    },
    { key: 'status', header: 'Status', render: (o) => <StatusBadge status={o.status} /> },
    {
      key: 'actions',
      header: 'Actions',
      hideable: false,
      render: (o) => {
        const paused = o.subscriptionStatus === 'Paused'
        return (
          <div className="flex flex-wrap gap-1.5">
            <IconButton
              aria-label={`Renew ${o.name}`}
              title="Renew"
              className="border-primary bg-primary text-primary-foreground hover:bg-primary/90 hover:text-primary-foreground"
              onClick={() => setDialog({ id: o.id, renewal: true })}
            >
              <RefreshCw className="size-3.5" aria-hidden="true" />
            </IconButton>
            <IconButton
              aria-label={`Manage ${o.name}`}
              title="Manage plan and modules"
              onClick={() => setDialog({ id: o.id, renewal: false })}
            >
              <SlidersHorizontal className="size-3.5" aria-hidden="true" />
            </IconButton>
            <IconButton
              aria-label={`${paused ? 'Resume' : 'Pause'} ${o.name}`}
              title={paused ? 'Resume' : 'Pause'}
              className={
                paused
                  ? 'hover:border-emerald/40 hover:bg-emerald/10 hover:text-emerald'
                  : 'hover:border-amber/40 hover:bg-amber/10 hover:text-amber'
              }
              onClick={() =>
                pause.mutate(
                  { id: o.id, pause: !paused },
                  { onError: (e) => setActionError(apiMessage(e)) },
                )
              }
            >
              {paused ? (
                <Play className="size-3.5" aria-hidden="true" />
              ) : (
                <Pause className="size-3.5" aria-hidden="true" />
              )}
            </IconButton>
            <IconButton
              aria-label={`History of ${o.name}`}
              title="History"
              onClick={() => navigate(`/admin/organizations/${o.id}?tab=history`)}
            >
              <History className="size-3.5" aria-hidden="true" />
            </IconButton>
          </div>
        )
      },
    },
  ]

  return (
    <>
      <AdminHeading
        eyebrow="Billing"
        title="Subscriptions"
        description="Track onboarding, expiry, renewal and selected modules for every organization."
      />

      <div className="mb-6 grid gap-4 md:grid-cols-3">
        {PLANS.map((plan) => {
          const d = PLAN_DEFAULTS[plan]
          return (
            <div key={plan} className="panel p-5">
              <PlanPill plan={plan} />
              <p className="mt-3 text-2xl font-bold tabular-nums">
                {d.identifiers.toLocaleString('en-IN')} identifiers
              </p>
              <p className="mt-1 text-[12px] text-muted-foreground">
                Default allowance · {d.orgAdmins} Org Admin{d.orgAdmins > 1 ? 's' : ''} ·{' '}
                {d.analysts} Analysts
              </p>
            </div>
          )
        })}
      </div>

      <ActionError message={actionError} onClose={() => setActionError(null)} />
      <AdminTable
        rows={data?.items}
        total={data?.totalCount}
        table={table}
        isLoading={isLoading || isFetching}
        error={error}
        onRetry={() => void refetch()}
        columns={columns}
        rowKey={(o) => o.id}
        searchPlaceholder="Search subscriptions…"
        filters={[
          { key: 'plan', label: 'Plan', options: PLANS },
          { key: 'status', label: 'Status', options: DISPLAY_STATUSES },
          {
            key: 'expiresWithinDays',
            label: 'Expiry',
            options: [
              { value: '7', label: 'Within 7 days' },
              { value: '30', label: 'Within 30 days' },
              { value: '90', label: 'Within 90 days' },
            ],
          },
        ]}
        title="Organization subscriptions"
        subtitle="Dates use India time. Sorted by expiry – the next to expire first."
        minWidth={1200}
        emptyTitle="No subscriptions yet"
      />

      {dialog && (
        <SubscriptionDialog
          id={dialog.id}
          renewal={dialog.renewal}
          onClose={() => setDialog(null)}
        />
      )}
    </>
  )
}

const PRIORITY_OPTIONS = ['Critical', 'High', 'Medium', 'Low']
const TAKEDOWN_STATUS_OPTIONS = (Object.keys(TAKEDOWN_STATUS_LABELS) as TakedownStatus[]).map(
  (s) => ({ value: s, label: TAKEDOWN_STATUS_LABELS[s] }),
)

/** Neutralises spreadsheet formulas in CSV cells (CSV injection) and escapes quotes. */
export function TakedownsPage() {
  const table = useTableState({ sort: '-filedOn' })
  const { data, isLoading, isFetching, error, refetch } = useTakedowns(table.params)
  const organizationFilter = useOrganizationFilter<Takedown>(true)
  const [viewing, setViewing] = useState<Takedown | null>(null)
  const [filing, setFiling] = useState(false)

  const exportCsv = () => {
    const rows = data?.items ?? []
    const header = [
      'Case ID',
      'Organization',
      'Target',
      'Detection',
      'URL',
      'Priority',
      'Status',
      'Filed',
      'Due',
    ]
    const lines = rows.map((t) =>
      [
        t.reference,
        t.organizationName,
        t.title,
        t.vector,
        t.targetUrl,
        t.priority,
        TAKEDOWN_STATUS_LABELS[t.status],
        t.filedOn,
        t.dueOn,
      ]
        .map(csvCell)
        .join(','),
    )
    const url = URL.createObjectURL(
      new Blob([[header.map(csvCell).join(','), ...lines].join('\r\n')], { type: 'text/csv' }),
    )
    const link = document.createElement('a')
    link.href = url
    link.download = `takedown-requests-${new Date().toISOString().slice(0, 10)}.csv`
    link.click()
    setTimeout(() => URL.revokeObjectURL(url), 1000)
  }

  const columns: AdminColumn<Takedown>[] = [
    {
      key: 'id',
      header: 'Case ID',
      hideable: false,
      render: (t) => <span className="font-mono text-[12px] font-semibold">{t.reference}</span>,
    },
    {
      key: 'org',
      header: 'Organization',
      render: (t) => <Stacked main={<b>{t.organizationName}</b>} sub={t.rootDomain} />,
    },
    {
      key: 'target',
      header: 'Reported target',
      render: (t) => (
        <div className="min-w-0 max-w-[340px]">
          <b className="block">{t.title}</b>
          <span className="block text-[11px] text-muted-foreground">{t.vector}</span>
          <span
            className="block truncate font-mono text-[11px] text-muted-foreground"
            title={t.targetUrl}
          >
            {t.targetUrl}
          </span>
        </div>
      ),
    },
    { key: 'priority', header: 'Priority', render: (t) => <StatusBadge status={t.priority} /> },
    {
      key: 'status',
      header: 'Status',
      render: (t) => <StatusBadge status={TAKEDOWN_STATUS_LABELS[t.status]} />,
    },
    {
      key: 'due',
      header: 'Due date',
      render: (t) => (
        <Stacked
          main={t.status === 'TakenDown' ? 'Resolved' : formatDate(t.dueOn)}
          sub={`Filed ${formatDate(t.filedOn)}`}
        />
      ),
    },
    {
      key: 'actions',
      header: 'Actions',
      hideable: false,
      render: (t) => <RowButton onClick={() => setViewing(t)}>View</RowButton>,
    },
  ]

  return (
    <>
      <AdminHeading
        eyebrow="Brand Defense · Takedown operations"
        title="Takedown requests"
        description="Track reported targets, review evidence and update case status."
        actions={
          <>
            <RowButton
              className="h-10 px-4 text-[13px]"
              onClick={exportCsv}
              disabled={!data?.items.length}
              title="Exports the rows shown"
            >
              <Download className="size-4" aria-hidden="true" /> Export CSV
            </RowButton>
            <RowButton
              tone="primary"
              className="h-10 px-5 text-[13px]"
              onClick={() => setFiling(true)}
            >
              <Plus className="size-4" aria-hidden="true" /> File takedown
            </RowButton>
          </>
        }
      />
      <AdminTable
        rows={data?.items}
        total={data?.totalCount}
        table={table}
        isLoading={isLoading || isFetching}
        error={error}
        onRetry={() => void refetch()}
        columns={columns}
        rowKey={(t) => t.id}
        searchPlaceholder="Search by case, target or link…"
        filters={[
          { key: 'priority', label: 'Priority', options: PRIORITY_OPTIONS },
          { key: 'status', label: 'Status', options: TAKEDOWN_STATUS_OPTIONS },
          ...organizationFilter,
        ]}
        title={`All organizations' requests (${data?.totalCount ?? 0})`}
        subtitle="Requests filed by or for every organization"
        minWidth={1100}
        emptyTitle="No takedown requests yet"
      />
      {viewing && <TakedownDialog takedown={viewing} onClose={() => setViewing(null)} />}
      {filing && <FileTakedownForm onClose={() => setFiling(false)} />}
    </>
  )
}

export function ActivityPage() {
  return (
    <>
      <AdminHeading
        title="Activity log"
        description="Every administrative change, newest first (append-only audit log)."
      />
      <ActivityTable />
    </>
  )
}
