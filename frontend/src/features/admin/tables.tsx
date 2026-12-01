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
  useResetUserMfa,
  useSetUserSuspended,
  useUsers,
} from './api'
import type { Activity, AdminUser, Identifier, Invitation, ListParams } from './api'
import { apiMessage, formatDateTime, invitationLine } from './format'
import { InvitationDialog, ResetMfaDialog, ReviewIdentifierDialog, UserForm } from './forms'
import { ConfirmModal, RowButton, Stacked, StatusBadge } from './ui'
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
  const suspend = useSetUserSuspended()
  const resend = useResendInvitation()
  const resetMfa = useResetUserMfa()
  const [resettingMfa, setResettingMfa] = useState<AdminUser | null>(null)
  const [resetMfaError, setResetMfaError] = useState<string | null>(null)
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
          <RowButton onClick={() => setEditing(u)}>Edit</RowButton>
          {u.status === 'Disabled' ? (
            <RowButton onClick={() => suspend.mutate({ id: u.id, suspend: false }, { onError })}>
              Activate
            </RowButton>
          ) : (
            <RowButton tone="danger" onClick={() => setSuspending(u)}>
              Suspend
            </RowButton>
          )}
          <RowButton
            disabled={u.status !== 'PendingInvitation' && u.status !== 'SetupPending'}
            title={u.status === 'Active' ? 'Already activated' : undefined}
            onClick={() => resend.mutate(u.id, { onSuccess: setInvitation, onError })}
          >
            Credential resend
          </RowButton>
          {u.status === 'Active' && u.mfaEnabled && (
            <RowButton
              onClick={() => {
                setResetMfaError(null)
                setResettingMfa(u)
              }}
            >
              Reset 2-step
            </RowButton>
          )}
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
        ]}
        title={title}
        headerActions={headerActions}
        emptyTitle="No users yet"
        emptyDescription="Add an Org Admin to give the organization access."
      />
      {editing && <UserForm user={editing} onClose={() => setEditing(null)} />}
      {resettingMfa && (
        <ResetMfaDialog
          user={resettingMfa}
          busy={resetMfa.isPending}
          error={resetMfaError}
          onSubmit={(proof) =>
            resetMfa.mutate(
              { id: resettingMfa.id, ...proof },
              {
                onSuccess: () => setResettingMfa(null),
                onError: (e) => setResetMfaError(apiMessage(e)),
              },
            )
          }
          onClose={() => setResettingMfa(null)}
        />
      )}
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
          <RowButton tone="danger" onClick={() => setRemoving(i)}>
            Remove
          </RowButton>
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
        <ConfirmModal
          title="Remove identifier?"
          message={
            <>
              <b className="text-foreground">{removing.value}</b> will no longer be monitored. Its
              history is kept.
            </>
          }
          confirmLabel="Remove"
          onConfirm={() =>
            remove.mutate(removing.id, { onError: (e) => setActionError(apiMessage(e)) })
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
      minWidth={760}
      emptyTitle="No activity yet"
      emptyDescription="Every change made in the CPanel is recorded here."
    />
  )
}
