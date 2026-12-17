import { CalendarDays, ShieldCheck, UserCog } from 'lucide-react'
import type { ReactNode } from 'react'
import { cn } from '../../lib/cn'
import type { AdminColumn } from '../admin/AdminTable'
import { ROLE_LABELS, USER_STATUS_LABELS } from '../admin/api'
import { formatDate, formatDateTime, invitationLine } from '../admin/format'
import { Stacked, StatusBadge } from '../admin/ui'
import type { TeamMember } from '../workspace/team-api'
import { initials } from './member-text'

/** Columns of the Members tab: member (avatar, name, e-mail), role, status, joined and the row menu. */
export function memberColumns(
  actions: (member: TeamMember) => ReactNode,
): AdminColumn<TeamMember>[] {
  return [
    {
      key: 'member',
      header: 'Member',
      hideable: false,
      render: (u) => (
        <div className="flex min-w-0 items-center gap-3">
          <span
            className="grid size-9 shrink-0 place-items-center rounded-lg border border-border bg-primary/10 text-[12px] font-bold text-primary"
            aria-hidden="true"
          >
            {initials(u.name)}
          </span>
          <span className="min-w-0">
            <span className="flex items-center gap-2 font-semibold">
              <span className="truncate">{u.name}</span>
              {u.isSelf && (
                <span className="rounded-full bg-surface-2 px-2 py-0.5 text-[10px] font-semibold text-muted-foreground">
                  You
                </span>
              )}
            </span>
            <span className="block truncate font-mono text-[11.5px] text-muted-foreground">
              {u.email}
            </span>
          </span>
        </div>
      ),
    },
    {
      key: 'role',
      header: 'Role',
      render: (u) => (
        <span
          className={cn(
            'inline-flex items-center gap-1.5 rounded-md border px-2.5 py-1 text-[12px] font-semibold',
            u.role === 'OrgAdmin'
              ? 'border-primary/40 bg-primary/10 text-primary'
              : 'border-emerald/40 bg-emerald/10 text-emerald',
          )}
        >
          {u.role === 'OrgAdmin' ? (
            <UserCog className="size-3.5" aria-hidden="true" />
          ) : (
            <ShieldCheck className="size-3.5" aria-hidden="true" />
          )}
          {ROLE_LABELS[u.role]}
        </span>
      ),
    },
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
      key: 'joined',
      header: 'Joined',
      render: (u) => (
        <span className="inline-flex items-center gap-1.5 font-mono text-[12px] text-muted-foreground">
          <CalendarDays className="size-3.5" aria-hidden="true" />
          {formatDate(u.createdAt)}
        </span>
      ),
    },
    { key: 'actions', header: 'Actions', hideable: false, render: actions },
  ]
}
