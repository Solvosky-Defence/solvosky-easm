import { Clock, ShieldCheck, UserCog, Users } from 'lucide-react'
import { StatCard } from '../../components/ui/StatCard'
import type { TeamSummary } from '../workspace/team-api'

/** Members, Org Admins, Analysts and pending invitations of the organisation. */
export function TeamStatCards({
  summary,
  loading,
}: {
  summary: TeamSummary | undefined
  loading: boolean
}) {
  return (
    <div className="grid grid-cols-2 gap-3 lg:grid-cols-4" aria-label="Team summary">
      <StatCard
        label="Total members"
        value={summary?.total}
        loading={loading}
        description={
          summary ? `${summary.active} active · ${summary.suspended} suspended` : 'Across all roles'
        }
        icon={<Users className="size-4" aria-hidden="true" />}
      />
      <StatCard
        label="Org Admins"
        value={summary?.orgAdmins}
        loading={loading}
        accent="high"
        description="Full workspace access"
        icon={<UserCog className="size-4" aria-hidden="true" />}
      />
      <StatCard
        label="Analysts"
        value={summary?.analysts}
        loading={loading}
        accent="emerald"
        description="Findings and takedowns"
        icon={<ShieldCheck className="size-4" aria-hidden="true" />}
      />
      <StatCard
        label="Pending invitations"
        value={summary?.pending}
        loading={loading}
        accent="violet"
        description="Not signed in and set up yet"
        icon={<Clock className="size-4" aria-hidden="true" />}
      />
    </div>
  )
}
