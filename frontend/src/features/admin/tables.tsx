import { Ban, MailPlus, Pencil, Trash2, UserCheck } from 'lucide-react'
import { useState } from 'react'
import type { ReactNode } from 'react'
import { AdminTable } from './AdminTable'
import type { AdminColumn } from './AdminTable'
import {
  ROLE_LABELS,
  USER_STATUS_LABELS,
  useActivity,
  useIdentifierTypes,
  useIdentifiers,
  useOrganizations,
  useRemoveIdentifier,
  useResendInvitation,
  useSetUserSuspended,
  useUsers,
} from './api'
import type { Activity, AdminUser, Identifier, Invitation, ListParams } from './api'
import { apiMessage, formatDateTime, invitationLine } from './format'
import { InvitationDialog, ReviewIdentifierDialog, UserForm } from './forms'
import { ConfirmModal, IconButton, RowButton, Stacked, StatusBadge } from './ui'
import { useOrganizationFilter } from './org-filter'
import { RemoveIdentifierDialog } from './RemoveIdentifierDialog'
import { TableHistoryControls } from './history/TableHistoryControls'
import { useTableState } from './use-table-state'

// Server-side tables used both on their own CPanel page and inside an organization's tabs.

export function ActionError({ message, onClose }: { message: string | null; onClose: () => void }) {
  if (!message) return null
  return (
    <p
      role="alert"
      className="mb-3 flex items-start justify-between gap-3 rounded-xl border border-critical/30 bg-critical/10 px-4 py-2.5 text-[12.5px] text-critical"
    >
      {message}
      <button type="button" className="font-semibold underline" onClick={onClose}>
        Dismiss
      </button>
    </p>
  )
}

export function UsersTable({
  fixed = {},
  showOrg = true,
  title,
  headerActions,
}: {
  fixed?: ListParams
  showOrg?: boolean
  title?: ReactNode
  headerActions?: ReactNode
}) {
  const table = useTableState(fixed)
  const { data, isLoading, isFetching, error, refetch } = useUsers(table.params)
  const organizationFilter = useOrganizationFilter<AdminUser>(showOrg)
  const suspend = useSetUserSuspended()
  const resend = useResendInvitation()
  const [editing, setEditing] = useState<AdminUser | null>(null)
  const [suspending, setSuspending] = useState<AdminUser | null>(null)
  const [invitation, setInvitation] = useState<Invitation | null>(null)
  const [actionError, setActionError] = useState<string | null>(null)

  const onError = (e: unknown) => setActionError(apiMessage(e))

  const columns: AdminColumn<AdminUser>[] = [
    {
      key: 'id',
      header: 'User ID',
      render: (u) => <span className="font-mono text-[12px]">{u.reference ?? '—'}</span>,
    },
    {
      key: 'user',
      header: 'User',
      hideable: false,
      render: (u) => <Stacked main={<b>{u.name}</b>} sub={u.email} />,
    },
    ...(showOrg
      ? [
          {
            key: 'org',
            header: 'Organization',
            render: (u: AdminUser) => u.organizationName ?? '—',
          },
        ]
      : []),
    { key: 'role', header: 'Role', render: (u) => ROLE_LABELS[u.role] },
    {
      key: 'status',
      header: 'Status',
      render: (u) => (
        <Stacked
          main={<StatusBadge status={USER_STATUS_LABELS[u.status]} />}
          sub={
            u.status === 'PendingInvitation' || u.status === 'SetupPending'
              ? invitationLine(u)
              : u.lastSignInAt
                ? `Last sign-in ${formatDateTime(u.lastSignInAt)}`
                : 'Never signed in'
          }
        />
      ),
    },
    {
      key: 'actions',
      header: 'Actions',
      hideable: false,
      render: (u) => (
        <div className="flex flex-wrap gap-1.5">
          <IconButton aria-label={`Edit ${u.name}`} title="Edit" onClick={() => setEditing(u)}>
            <Pencil className="size-3.5" aria-hidden="true" />
          </IconButton>
          {u.status === 'Disabled' ? (
            <IconButton
              aria-label={`Activate ${u.name}`}
              title="Activate"
              className="hover:border-emerald/40 hover:bg-emerald/10 hover:text-emerald"
              onClick={() => suspend.mutate({ id: u.id, suspend: false }, { onError })}
            >
              <UserCheck className="size-3.5" aria-hidden="true" />
            </IconButton>
          ) : (
            <IconButton
              aria-label={`Suspend ${u.name}`}
              title="Suspend"
              className="hover:border-critical/40 hover:bg-critical/10 hover:text-critical"
              onClick={() => setSuspending(u)}
            >
              <Ban className="size-3.5" aria-hidden="true" />
            </IconButton>
          )}
          <IconButton
            aria-label={`Resend credentials to ${u.name}`}
            title={
              u.status === 'PendingInvitation' || u.status === 'SetupPending'
                ? 'Resend credentials'
                : 'Credentials already used – the account is set up'
            }
            disabled={u.status !== 'PendingInvitation' && u.status !== 'SetupPending'}
            onClick={() => resend.mutate(u.id, { onSuccess: setInvitation, onError })}
          >
            <MailPlus className="size-3.5" aria-hidden="true" />
          </IconButton>
        </div>
      ),
    },
  ]

  return (
    <>
      <ActionError message={actionError} onClose={() => setActionError(null)} />
      <AdminTable
        rows={data?.items}
        total={data?.totalCount}
        table={table}
        isLoading={isLoading || isFetching}
        error={error}
        onRetry={() => void refetch()}
        columns={columns}
        rowKey={(u) => u.id}
        searchPlaceholder="Search by name, e-mail or ID…"
        filters={[
          {
            key: 'role',
            label: 'Role',
            options: [
              { value: 'OrgAdmin', label: 'Org Admin' },
              { value: 'Analyst', label: 'Analyst' },
            ],
          },
          {
            key: 'status',
            label: 'Status',
            options: (['PendingInvitation', 'SetupPending', 'Active', 'Disabled'] as const).map(
              (s) => ({ value: s, label: USER_STATUS_LABELS[s] }),
            ),
          },
          ...organizationFilter,
        ]}
        title={title}
        headerActions={headerActions}
        emptyTitle="No users yet"
        emptyDescription="Add an Org Admin to give the organization access."
      />
      {editing && <UserForm user={editing} onClose={() => setEditing(null)} />}
      {invitation && (
        <InvitationDialog invitation={invitation} onClose={() => setInvitation(null)} />
      )}
      {suspending && (
        <ConfirmModal
          title="Suspend user?"
          message={
            <>
              <b className="text-foreground">{suspending.name}</b> ({suspending.email}) is signed
              out everywhere and cannot sign in until reactivated.
            </>
          }
          confirmLabel="Suspend user"
          onConfirm={() => suspend.mutate({ id: suspending.id, suspend: true }, { onError })}
          onClose={() => setSuspending(null)}
        />
      )}
    </>
  )
}

export function IdentifiersTable({
  fixed = {},
  showOrg = true,
  title,
  subtitle,
  headerActions,
}: {
  fixed?: ListParams
  showOrg?: boolean
  title?: ReactNode
  subtitle?: ReactNode
  headerActions?: ReactNode
}) {
  const table = useTableState(fixed)
  const { data, isLoading, isFetching, error, refetch } = useIdentifiers(table.params)
  const { data: types = [] } = useIdentifierTypes()
  const organizationFilter = useOrganizationFilter<Identifier>(showOrg)
  const remove = useRemoveIdentifier()
  const [reviewing, setReviewing] = useState<{ identifier: Identifier; approve: boolean } | null>(
    null,
  )
  const [removing, setRemoving] = useState<Identifier | null>(null)
  const [actionError, setActionError] = useState<string | null>(null)

  const columns: AdminColumn<Identifier>[] = [
    {
      key: 'value',
      header: 'Identifier',
      hideable: false,
      render: (i) => (
        <span className="block max-w-[320px] truncate font-semibold" title={i.value}>
          {i.value}
        </span>
      ),
    },
    ...(showOrg
      ? [{ key: 'org', header: 'Organization', render: (i: Identifier) => i.organizationName }]
      : []),
    {
      key: 'type',
      header: 'Type / Verification',
      render: (i) => <Stacked main={i.typeName} sub={<StatusBadge status={i.status} />} />,
    },
    {
      key: 'scan',
      header: 'Scan date / history',
      render: (i) => (
        <Stacked
          main={i.lastScannedAt ? formatDateTime(i.lastScannedAt) : 'Not scanned yet'}
          sub={`Added ${formatDateTime(i.submittedAt)}`}
        />
      ),
    },
    {
      key: 'review',
      header: 'Review',
      render: (i) =>
        i.reviewedAt ? (
          <Stacked main={formatDateTime(i.reviewedAt)} sub={i.reviewNote ?? '—'} />
        ) : (
          <span className="text-muted-foreground">Waiting</span>
        ),
    },
    {
      key: 'actions',
      header: 'Actions',
      hideable: false,
      render: (i) => (
        <div className="flex flex-wrap gap-1.5">
          {i.status !== 'Verified' && (
            <RowButton
              tone="primary"
              onClick={() => setReviewing({ identifier: i, approve: true })}
            >
              Verify
            </RowButton>
          )}
          {i.status === 'Pending' && (
            <RowButton onClick={() => setReviewing({ identifier: i, approve: false })}>
              Reject
            </RowButton>
          )}
          <IconButton
            aria-label={`Remove ${i.value}`}
            title="Remove"
            className="hover:border-critical/40 hover:text-critical"
            onClick={() => setRemoving(i)}
          >
            <Trash2 className="size-3.5" aria-hidden="true" />
          </IconButton>
        </div>
      ),
    },
  ]

  return (
    <>
      <ActionError message={actionError} onClose={() => setActionError(null)} />
      <AdminTable
        rows={data?.items}
        total={data?.totalCount}
        table={table}
        isLoading={isLoading || isFetching}
        error={error}
        onRetry={() => void refetch()}
        columns={columns}
        rowKey={(i) => i.id}
        serial
        searchPlaceholder="Search identifiers…"
        filters={[
          {
            key: 'type',
            label: 'Type',
            options: types.map((t) => ({ value: t.code, label: t.name })),
          },
          { key: 'status', label: 'Verification', options: ['Pending', 'Verified', 'Rejected'] },
          ...organizationFilter,
        ]}
        title={title}
        subtitle={subtitle}
        headerActions={headerActions}
        minWidth={1080}
        emptyTitle="No identifiers yet"
        emptyDescription="Identifiers (domains, IPs, apps, keywords…) define what is monitored for an organization."
      />
      {reviewing && (
        <ReviewIdentifierDialog
          identifier={reviewing.identifier}
          approve={reviewing.approve}
          onClose={() => setReviewing(null)}
        />
      )}
      {removing && (
        <RemoveIdentifierDialog
          value={removing.value}
          onRemove={(mode) =>
            remove.mutate(
              { id: removing.id, withResults: mode === 'withData' },
              { onError: (e) => setActionError(apiMessage(e)) },
            )
          }
          onClose={() => setRemoving(null)}
        />
      )}
    </>
  )
}

export function ActivityTable({
  fixed = {},
  showOrg = true,
  title,
}: {
  fixed?: ListParams
  showOrg?: boolean
  title?: ReactNode
}) {
  const table = useTableState(fixed)
  const { data, isLoading, isFetching, error, refetch } = useActivity(table.params)
  const { data: organizations } = useOrganizations({ pageSize: 100, sort: 'name' })

  const columns: AdminColumn<Activity>[] = [
    {
      key: 'at',
      header: 'Date (IST)',
      hideable: false,
      className: 'w-52',
      render: (a) => <span className="tabular-nums">{formatDateTime(a.occurredAt)}</span>,
    },
    ...(showOrg
      ? [
          {
            key: 'org',
            header: 'Organization',
            className: 'w-56',
            render: (a: Activity) => a.organizationName ?? 'Platform',
          },
        ]
      : []),
    { key: 'text', header: 'Activity', hideable: false, render: (a) => a.summary },
    { key: 'actor', header: 'By', className: 'w-44', render: (a) => a.actorName ?? 'System' },
  ]

  return (
    <AdminTable
      rows={data?.items}
      total={data?.totalCount}
      table={table}
      isLoading={isLoading || isFetching}
      error={error}
      onRetry={() => void refetch()}
      columns={columns}
      rowKey={(a) => a.id}
      searchPlaceholder="Search activity…"
      filters={
        showOrg
          ? [
              {
                key: 'organizationId',
                label: 'Organization',
                options: (organizations?.items ?? []).map((o) => ({ value: o.id, label: o.name })),
              },
            ]
          : []
      }
      title={title}
      headerActions={<TableHistoryControls table={table} exportUrl="/admin/activity/export" />}
      minWidth={760}
      emptyTitle="No activity yet"
      emptyDescription="Every change made in the CPanel is recorded here."
    />
  )
}
