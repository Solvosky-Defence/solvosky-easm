import { RowMenu } from '../../components/ui/RowMenu'
import type { RowMenuItem } from '../../components/ui/RowMenu'
import type { TeamMember } from '../workspace/team-api'

/** Why "Resend invitation" is greyed out for a member who cannot get a new invitation. */
function resendHint(member: TeamMember): string | undefined {
  if (member.status === 'Disabled') return 'Reactivate them first'
  if (member.status === 'Active') return 'Already signed in and set up'
  return undefined
}

/**
 * Row menu (⋮) of an Analyst the Org Admin manages: Rename, Resend invitation (only while the invitation is open)
 * and Suspend (or Reactivate). Their own account and other Org Admins have no menu (managed by SolvoSky support);
 * the server checks the same rules on every action.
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

  const hint = resendHint(member)
  const items: RowMenuItem[] = [
    { key: 'rename', label: 'Rename', onSelect: onRename },
    { key: 'resend', label: 'Resend invitation', onSelect: onResend, disabled: !!hint, hint },
    member.status === 'Disabled'
      ? { key: 'reactivate', label: 'Reactivate', onSelect: onReactivate }
      : { key: 'suspend', label: 'Suspend', onSelect: onSuspend, danger: true },
  ]

  return (
    <div className="flex justify-end">
      <RowMenu label={`Actions for ${member.name}`} items={items} />
    </div>
  )
}
