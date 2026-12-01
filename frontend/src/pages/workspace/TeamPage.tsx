import { Info, UserPlus, Users } from 'lucide-react'
import { useState } from 'react'
import { AdminTable } from '../../features/admin/AdminTable'
import type { AdminColumn } from '../../features/admin/AdminTable'
import { ROLE_LABELS, USER_STATUS_LABELS } from '../../features/admin/api'
import type { Invitation } from '../../features/admin/api'
import { apiMessage, formatDateTime, invitationLine, isEmail } from '../../features/admin/format'
import { InvitationDialog, ResetMfaDialog } from '../../features/admin/forms'
import { ActionError } from '../../features/admin/tables'
import {
  ConfirmModal,
  Field,
  fieldClass,
  Modal,
  RowButton,
  Stacked,
  StatusBadge,
} from '../../features/admin/ui'
import { useTableState } from '../../features/admin/use-table-state'
import { can, PERMISSIONS } from '../../features/workspace/access'
import { useMe } from '../../features/workspace/api'
import {
  useInviteAnalyst,
  useRenameMember,
  useResetMemberMfa,
  useResendMemberInvitation,
  useSetMemberSuspended,
  useTeam,
} from '../../features/workspace/team-api'
import type { TeamMember } from '../../features/workspace/team-api'
import { PageHeader } from '../PageHeader'

/**
 * Users of the Org Admin's organisation (spec 2.2). Org Admins invite and manage Analysts; Org Admin accounts are
 * managed by SolvoSky. The API enforces all of this – buttons are hidden only for convenience.
 */
export function TeamPage() {
  const { data: me } = useMe()
  const table = useTableState()
  const { data, isLoading, isFetching, error, refetch } = useTeam(table.params)
  const suspend = useSetMemberSuspended()
  const resend = useResendMemberInvitation()
  const resetMfa = useResetMemberMfa()
  const [resettingMfa, setResettingMfa] = useState<TeamMember | null>(null)
  const [resetMfaError, setResetMfaError] = useState<string | null>(null)
  const [inviting, setInviting] = useState(false)
  const [renaming, setRenaming] = useState<TeamMember | null>(null)
  const [suspending, setSuspending] = useState<TeamMember | null>(null)
  const [invitation, setInvitation] = useState<Invitation | null>(null)
  const [actionError, setActionError] = useState<string | null>(null)

  const onError = (e: unknown) => setActionError(apiMessage(e))
  const mayInvite = can(me, PERMISSIONS.usersAnalystCreate)

  const columns: AdminColumn<TeamMember>[] = [
    {
      key: 'user',
      header: 'User',
      hideable: false,
      render: (u) => (
        <Stacked
          main={
            <b>
              {u.name}
              {u.isSelf && (
                <span className="ml-2 rounded-full bg-surface-2 px-2 py-0.5 text-[10px] font-semibold text-muted-foreground">
                  You
                </span>
              )}
            </b>
          }
          sub={u.email}
        />
      ),
    },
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
      key: 'mfa',
      header: 'Two-step',
      render: (u) => (u.mfaEnabled ? 'On' : '—'),
    },
    {
      key: 'actions',
      header: 'Actions',
      hideable: false,
      render: (u) =>
        u.canManage ? (
          <div className="flex flex-wrap gap-1.5">
            <RowButton onClick={() => setRenaming(u)}>Rename</RowButton>
            {u.status === 'Disabled' ? (
              <RowButton onClick={() => suspend.mutate({ id: u.id, suspend: false }, { onError })}>
                Reactivate
              </RowButton>
            ) : (
              <RowButton tone="danger" onClick={() => setSuspending(u)}>
                Suspend
              </RowButton>
            )}
            {(u.status === 'PendingInvitation' || u.status === 'SetupPending') && (
              <RowButton onClick={() => resend.mutate(u.id, { onSuccess: setInvitation, onError })}>
                Resend invitation
              </RowButton>
            )}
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
        ) : (
          <span className="text-[11.5px] text-muted-foreground">
            {u.isSelf ? 'Your account' : 'Managed by SolvoSky'}
          </span>
        ),
    },
  ]

  return (
    <div>
      <PageHeader
        title="Users"
        icon={Users}
        description="People in your organisation. Invite Security Analysts and manage their access."
        actions={
          mayInvite && (
            <button
              type="button"
              onClick={() => setInviting(true)}
              className="inline-flex h-9 items-center gap-2 rounded-lg bg-primary px-4 text-sm font-semibold text-primary-foreground hover:bg-primary/90"
            >
              <UserPlus className="size-4" aria-hidden="true" /> Invite Analyst
            </button>
          )
        }
      />

      <p className="mb-4 flex gap-2 rounded-xl border border-border bg-surface-2 px-4 py-2.5 text-xs text-muted-foreground">
        <Info className="mt-0.5 size-4 shrink-0 text-primary" aria-hidden="true" />
        Analysts see findings and can request takedowns, but cannot see or manage users. Org Admin
        accounts are added and changed by SolvoSky support.
      </p>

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
        searchPlaceholder="Search by name or e-mail…"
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
        emptyTitle="No users yet"
        emptyDescription="Invite a Security Analyst to work on your organisation's findings."
        minWidth={760}
      />

      {inviting && (
        <InviteAnalystForm onClose={() => setInviting(false)} onInvited={setInvitation} />
      )}
      {renaming && <RenameForm member={renaming} onClose={() => setRenaming(null)} />}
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
          title="Suspend Analyst?"
          message={
            <>
              <b className="text-foreground">{suspending.name}</b> ({suspending.email}) is signed
              out everywhere and cannot sign in until you reactivate them.
            </>
          }
          confirmLabel="Suspend"
          onConfirm={() => suspend.mutate({ id: suspending.id, suspend: true }, { onError })}
          onClose={() => setSuspending(null)}
        />
      )}
    </div>
  )
}

function InviteAnalystForm({
  onClose,
  onInvited,
}: {
  onClose: () => void
  onInvited: (invitation: Invitation) => void
}) {
  const invite = useInviteAnalyst()
  const [name, setName] = useState('')
  const [email, setEmail] = useState('')
  const [error, setError] = useState<string | null>(null)

  const submit = () => {
    const problem =
      (name.trim().length < 2 ? 'Enter the full name.' : null) ??
      (!isEmail(email.trim()) ? 'Enter a valid e-mail address.' : null)
    if (problem) return setError(problem)

    invite.mutate(
      { name: name.trim(), email: email.trim().toLowerCase() },
      {
        onSuccess: (invitation) => {
          onClose()
          onInvited(invitation)
        },
        onError: (e) => setError(apiMessage(e)),
      },
    )
  }

  return (
    <Modal
      title="Invite Analyst"
      description="They receive an invitation e-mail with a one-time temporary password."
      onClose={onClose}
      onSubmit={submit}
      submitLabel={invite.isPending ? 'Inviting…' : 'Send invitation'}
      error={error}
    >
      <Field label="Full name">
        <input
          className={fieldClass}
          value={name}
          maxLength={100}
          autoFocus
          onChange={(e) => setName(e.target.value)}
        />
      </Field>
      <Field
        label="Work e-mail"
        hint="Used to sign in. Your organisation's Analyst seat allowance is checked."
      >
        <input
          type="email"
          className={fieldClass}
          value={email}
          maxLength={254}
          onChange={(e) => setEmail(e.target.value)}
        />
      </Field>
    </Modal>
  )
}

function RenameForm({ member, onClose }: { member: TeamMember; onClose: () => void }) {
  const rename = useRenameMember()
  const [name, setName] = useState(member.name)
  const [error, setError] = useState<string | null>(null)

  const submit = () => {
    if (name.trim().length < 2) return setError('Enter the full name.')
    rename.mutate(
      { id: member.id, name: name.trim() },
      { onSuccess: onClose, onError: (e) => setError(apiMessage(e)) },
    )
  }

  return (
    <Modal
      title="Rename Analyst"
      description={member.email}
      onClose={onClose}
      onSubmit={submit}
      submitLabel={rename.isPending ? 'Saving…' : 'Save'}
      error={error}
    >
      <Field label="Full name">
        <input
          className={fieldClass}
          value={name}
          maxLength={100}
          autoFocus
          onChange={(e) => setName(e.target.value)}
        />
      </Field>
    </Modal>
  )
}
