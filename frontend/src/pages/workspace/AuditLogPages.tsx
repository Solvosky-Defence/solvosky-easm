import { ScrollText } from 'lucide-react'
import { can, PERMISSIONS } from '../../features/workspace/access'
import { useMe } from '../../features/workspace/api'
import { ActivityLog } from '../../features/team/activity/ActivityLog'
import type { ActivityScope } from '../../features/team/activity/api'
import { PageHeader } from '../PageHeader'

const PAGES: Record<ActivityScope, { title: string; description: string }> = {
  admins: {
    title: 'Admin Activity',
    description: 'Actions of your Org Admins, and changes made by SolvoSky support or the system.',
  },
  users: {
    title: 'User Activity',
    description: 'Actions of your Analysts: sign-ins, pages opened, findings work and exports.',
  },
}

/** One Audit Log page; the API checks the Org Admin permission again on every request. */
function AuditLogPage({ scope }: { scope: ActivityScope }) {
  const { data: me } = useMe()
  const page = PAGES[scope]
  return (
    <div>
      <PageHeader
        title={page.title}
        icon={ScrollText}
        description={page.description}
        breadcrumbs={[{ label: 'Audit Log' }, { label: page.title }]}
      />
      <ActivityLog key={scope} scope={scope} canExport={can(me, PERMISSIONS.reportsGenerate)} />
    </div>
  )
}

export const AdminActivityPage = () => <AuditLogPage scope="admins" />

export const UserActivityPage = () => <AuditLogPage scope="users" />
