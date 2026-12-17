import { Plus, Users } from 'lucide-react'
import { useState } from 'react'
import type { Invitation } from '../../features/admin/api'
import { InvitationDialog } from '../../features/admin/forms'
import { MembersTab } from '../../features/team/MembersTab'
import { InviteAnalystForm } from '../../features/team/TeamForms'
import { can, PERMISSIONS } from '../../features/workspace/access'
import { useMe } from '../../features/workspace/api'
import { PageHeader } from '../PageHeader'

/**
 * Users of the Org Admin's organisation (spec 2.2): counters, role chips and the member table (who did what is
 * in Audit Log). The organisation has two roles only – Org Admin and Analyst. Org Admins invite and manage Analysts;
 * Org Admin accounts are managed by SolvoSky. The API enforces all of this – buttons are hidden only for convenience.
 */
export function TeamPage() {
  const { data: me } = useMe()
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
              className="group inline-flex h-10 items-center gap-2.5 rounded-lg bg-primary pl-1.5 pr-4 text-sm font-semibold text-primary-foreground shadow-md shadow-primary/25 ring-1 ring-inset ring-white/15 transition duration-150 hover:-translate-y-px hover:bg-primary/90 hover:shadow-lg hover:shadow-primary/30 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/50 focus-visible:ring-offset-2 focus-visible:ring-offset-background active:translate-y-0"
            >
              <span className="grid size-7 place-items-center rounded-md bg-white/15 transition-transform duration-150 group-hover:rotate-90 motion-reduce:transition-none">
                <Plus className="size-4" aria-hidden="true" />
              </span>
              Add user
            </button>
          )
        }
      />

      <div className="space-y-4">
        <MembersTab onInvitation={setInvitation} />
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
