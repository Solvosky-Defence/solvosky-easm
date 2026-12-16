import { MoreVertical } from 'lucide-react'
import { IconPopover } from '../../components/ui/Popover'
import type { TeamMember } from '../workspace/team-api'

const ITEM =
  'block w-full rounded-md px-3 py-1.5 text-left text-[13px] hover:bg-accent focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring'

/**
 * Row menu (⋮) of a member the Org Admin may manage: rename, suspend or reactivate, resend the invitation.
 * Their own account and other Org Admins have no menu (managed by SolvoSky support).
 */
export function MemberActions({
  member,
  onRename,
  onSuspend,
  onReactivate,
  onResend,
}: {
  member: TeamMember
  onRename: () => void
  onSuspend: () => void
  onReactivate: () => void
  onResend: () => void
}) {
  if (!member.canManage) {
    return (
      <span className="text-[11.5px] text-muted-foreground">
        {member.isSelf ? 'Your account' : 'Managed by SolvoSky'}
      </span>
    )
  }

  const pending = member.status === 'PendingInvitation' || member.status === 'SetupPending'
  return (
    <div className="flex justify-end">
      <IconPopover
        label={`Actions for ${member.name}`}
        size="sm"
        icon={<MoreVertical className="size-4" aria-hidden="true" />}
      >
        <div className="min-w-44 p-1" role="menu">
          <button type="button" role="menuitem" className={ITEM} onClick={onRename}>
            Rename
          </button>
          {pending && (
            <button type="button" role="menuitem" className={ITEM} onClick={onResend}>
              Resend invitation
            </button>
          )}
          {member.status === 'Disabled' ? (
            <button type="button" role="menuitem" className={ITEM} onClick={onReactivate}>
              Reactivate
            </button>
          ) : (
            <button
              type="button"
              role="menuitem"
              className={`${ITEM} text-critical`}
              onClick={onSuspend}
            >
              Suspend
            </button>
          )}
        </div>
      </IconPopover>
    </div>
  )
}
