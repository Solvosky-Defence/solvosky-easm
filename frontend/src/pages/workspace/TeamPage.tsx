import { Info, UserPlus, Users } from 'lucide-react'
import { useState } from 'react'
import type { Invitation } from '../../features/admin/api'
import { InvitationDialog } from '../../features/admin/forms'
import { MembersTab } from '../../features/team/MembersTab'
import { TeamActivityTab } from '../../features/team/TeamActivityTab'
import { InviteAnalystForm } from '../../features/team/TeamForms'
import { TeamTabs } from '../../features/team/TeamTabs'
import type { TeamTab } from '../../features/team/TeamTabs'
import { can, PERMISSIONS } from '../../features/workspace/access'
import { useMe } from '../../features/workspace/api'
import { PageHeader } from '../PageHeader'

/**
 * Users of the Org Admin's organisation (spec 2.2): Members (counters, role chips, table) and Activity (changes to
 * users). The organisation has two roles only – Org Admin and Analyst. Org Admins invite and manage Analysts;
 * Org Admin accounts are managed by SolvoSky. The API enforces all of this – buttons are hidden only for convenience.
 */
export function TeamPage() {
  const { data: me } = useMe()
  const [tab, setTab] = useState<TeamTab>('members')
  const [inviting, setInviting] = useState(false)
  const [invitation, setInvitation] = useState<Invitation | null>(null)
  const mayInvite = can(me, PERMISSIONS.usersAnalystCreate)
  const organisation = me?.organization?.name

  return (
    <div>
      <PageHeader
        title="Users"
        icon={Users}
        description={
          organisation
            ? `Manage access and roles for ${organisation}.`
            : 'Manage access and roles in your organisation.'
        }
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

      <TeamTabs value={tab} onChange={setTab} />

      <div
        id={`team-panel-${tab}`}
        role="tabpanel"
        aria-labelledby={`team-tab-${tab}`}
        className="mt-4 space-y-4"
      >
        {tab === 'members' ? (
          <>
            <p className="flex gap-2 rounded-xl border border-border bg-surface-2 px-4 py-2.5 text-xs text-muted-foreground">
              <Info className="mt-0.5 size-4 shrink-0 text-primary" aria-hidden="true" />
              Two roles: Org Admins manage the workspace and its users; Analysts work on findings
              and takedowns but cannot see or manage users. Org Admin accounts are changed by
              SolvoSky support.
            </p>
            <MembersTab onInvitation={setInvitation} />
          </>
        ) : (
          <TeamActivityTab />
        )}
      </div>

      {inviting && (
        <InviteAnalystForm onClose={() => setInviting(false)} onInvited={setInvitation} />
      )}
      {invitation && (
        <InvitationDialog invitation={invitation} onClose={() => setInvitation(null)} />
      )}
    </div>
  )
}
