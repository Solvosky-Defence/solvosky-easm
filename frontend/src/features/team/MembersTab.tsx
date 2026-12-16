import { useState } from 'react'
import { AdminTable } from '../admin/AdminTable'
import { USER_STATUS_LABELS } from '../admin/api'
import type { Invitation } from '../admin/api'
import { apiMessage } from '../admin/format'
import { ActionError } from '../admin/tables'
import { ConfirmModal } from '../admin/ui'
import { useTableState } from '../admin/use-table-state'
import {
  useResendMemberInvitation,
  useSetMemberSuspended,
  useTeam,
  useTeamSummary,
} from '../workspace/team-api'
import type { TeamMember } from '../workspace/team-api'
import { memberColumns } from './member-columns'
import { MemberActions } from './MemberActions'
import { RoleChips } from './RoleChips'
import { RenameForm } from './TeamForms'
import { TeamStatCards } from './TeamStatCards'

/** Members tab: counters, role chips with search, and the member table with its row menu. */
export function MembersTab({ onInvitation }: { onInvitation: (invitation: Invitation) => void }) {
  const table = useTableState()
  const { data, isLoading, isFetching, error, refetch } = useTeam(table.params)
  const summary = useTeamSummary()
  const suspend = useSetMemberSuspended()
  const resend = useResendMemberInvitation()
  const [renaming, setRenaming] = useState<TeamMember | null>(null)
  const [suspending, setSuspending] = useState<TeamMember | null>(null)
  const [actionError, setActionError] = useState<string | null>(null)
  const onError = (e: unknown) => setActionError(apiMessage(e))

  const columns = memberColumns((u) => (
    <MemberActions
      member={u}
      onRename={() => setRenaming(u)}
      onSuspend={() => setSuspending(u)}
      onReactivate={() => suspend.mutate({ id: u.id, suspend: false }, { onError })}
      onResend={() => resend.mutate(u.id, { onSuccess: onInvitation, onError })}
    />
  ))

  return (
    <div className="space-y-4">
      <TeamStatCards summary={summary.data} loading={summary.isLoading} />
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
        toolbarInPanel
        tabs={
          <RoleChips
            value={table.filters.role}
            onChange={(role) => table.setFilter('role', role)}
          />
        }
        searchPlaceholder="Search members by name or e-mail…"
        filters={[
          {
            key: 'status',
            label: 'Status',
            options: (['PendingInvitation', 'SetupPending', 'Active', 'Disabled'] as const).map(
              (s) => ({ value: s, label: USER_STATUS_LABELS[s] }),
            ),
          },
        ]}
        emptyTitle="No members match"
        emptyDescription="Invite a Security Analyst to work on your organisation's findings."
        minWidth={860}
      />

      {renaming && <RenameForm member={renaming} onClose={() => setRenaming(null)} />}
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
