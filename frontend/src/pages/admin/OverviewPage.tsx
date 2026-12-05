import { ArrowRight, Building2, Fingerprint, Gavel, Plus, Users } from 'lucide-react'
import { useState } from 'react'
import { Link, useNavigate } from 'react-router'
import { ListSkeleton } from '../../components/ui/Skeleton'
import { StatCard } from '../../components/ui/StatCard'
import { AdminTable } from '../../features/admin/AdminTable'
import type { AdminColumn } from '../../features/admin/AdminTable'
import { useOrganizations, useOverview } from '../../features/admin/api'
import type { Invitation, OrganizationListItem } from '../../features/admin/api'
import { formatDateTime, formatMoney } from '../../features/admin/format'
import { CreateOrganizationForm, InvitationDialog } from '../../features/admin/forms'
import { AdminHeading, OrgCell, RowButton, StatusBadge } from '../../features/admin/ui'

/** CPanel home (SRS 4.1): platform KPIs, organisations snapshot and recent activity. */
export function AdminOverviewPage() {
  const overview = useOverview()
  const organizations = useOrganizations({ pageSize: 8, sort: '-createdAt' })
  const navigate = useNavigate()
  const [creating, setCreating] = useState(false)
  const [invitation, setInvitation] = useState<{
    invitation: Invitation
    organizationId: string
  } | null>(null)
  const o = overview.data

  const columns: AdminColumn<OrganizationListItem>[] = [
    {
      key: 'org',
      header: 'Organization',
      render: (r) => <OrgCell name={r.name} detail={`${r.moduleCount} enabled modules`} />,
    },
    { key: 'plan', header: 'Plan', render: (r) => r.plan },
    { key: 'amount', header: 'Amount (INR)', render: (r) => formatMoney(r.amount) },
    {
      key: 'users',
      header: 'Users / allowed',
      render: (r) =>
        `${r.usage.orgAdmins + r.usage.analysts} / ${r.allowances.orgAdmins + r.allowances.analysts}`,
    },
    {
      key: 'ids',
      header: 'Identifiers',
      render: (r) => `${r.usage.identifiers} / ${r.allowances.identifiers}`,
    },
    { key: 'status', header: 'Status', render: (r) => <StatusBadge status={r.status} /> },
    {
      key: 'manage',
      header: '',
      render: (r) => (
        <RowButton onClick={() => navigate(`/admin/organizations/${r.id}`)}>
          Manage <ArrowRight className="size-3" aria-hidden="true" />
        </RowButton>
      ),
    },
  ]

  return (
    <>
      <AdminHeading
        title="Control center"
        description="One workspace. Complete visibility across your organizations."
        actions={
          <RowButton
            tone="primary"
            className="h-10 px-5 text-[13px]"
            onClick={() => setCreating(true)}
          >
            <Plus className="size-4" aria-hidden="true" /> Add organization
          </RowButton>
        }
      />

      {overview.error && (
        <p
          role="alert"
          className="mb-4 rounded-lg border border-critical/30 bg-critical/10 px-3 py-2 text-xs text-critical"
        >
          The overview could not be loaded.{' '}
          <button
            type="button"
            onClick={() => void overview.refetch()}
            className="font-semibold underline underline-offset-2"
          >
            Retry
          </button>
        </p>
      )}

      <div className="mb-6 grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <StatCard
          loading={overview.isLoading}
          label="Organizations"
          value={o?.organizations}
          description={
            o
              ? `${o.activeOrganizations} active · ${o.trialOrganizations} on trial · ${o.expiringWithin30Days} expiring in 30 days`
              : undefined
          }
          icon={<Building2 className="size-4" aria-hidden="true" />}
          accent="cyan"
        />
        <StatCard
          loading={overview.isLoading}
          label="Platform users"
          value={o?.users}
          description="Org Admins and Analysts"
          icon={<Users className="size-4" aria-hidden="true" />}
          accent="emerald"
        />
        <StatCard
          loading={overview.isLoading}
          label="Identifiers"
          value={o?.identifiers}
          description={o ? `${o.pendingIdentifiers} held for ownership review` : undefined}
          icon={<Fingerprint className="size-4" aria-hidden="true" />}
          accent="violet"
        />
        <StatCard
          loading={overview.isLoading}
          label="Open takedowns"
          value={o?.openTakedowns}
          description="Submitted or in review"
          icon={<Gavel className="size-4" aria-hidden="true" />}
          accent="high"
        />
      </div>

      <div className="grid gap-5 xl:grid-cols-[minmax(0,1fr)_360px]">
        <AdminTable
          rows={organizations.data?.items}
          isLoading={organizations.isLoading}
          error={organizations.error}
          onRetry={() => void organizations.refetch()}
          columns={columns}
          rowKey={(r) => r.id}
          toolbar={false}
          title="Organizations"
          subtitle="Most recently created"
          headerActions={
            <Link
              to="/admin/organizations"
              className="text-[13px] font-semibold text-primary hover:underline"
            >
              View all →
            </Link>
          }
          minWidth={820}
          emptyTitle="No organizations yet"
          emptyDescription="Add the first organization to start onboarding a customer."
        />

        <section className="panel flex flex-col overflow-hidden">
          <header className="flex items-center justify-between border-b border-border px-5 py-4">
            <h2 className="text-[15px] font-bold">Recent activity</h2>
            <Link
              to="/admin/activity"
              className="text-[12px] font-semibold text-primary hover:underline"
            >
              All activity →
            </Link>
          </header>
          <ul className="divide-y divide-border/60">
            {o?.recentActivity.map((a) => (
              <li key={a.id} className="flex gap-3 px-5 py-3">
                <span
                  className="mt-1.5 size-2 shrink-0 rounded-full bg-primary"
                  aria-hidden="true"
                />
                <div className="min-w-0">
                  <p className="text-[13px] font-medium leading-snug">{a.summary}</p>
                  <p className="mt-0.5 text-[11px] text-muted-foreground">
                    {formatDateTime(a.occurredAt)}
                    {a.actorName ? ` · ${a.actorName}` : ''}
                  </p>
                </div>
              </li>
            ))}
            {overview.error && (
              <li className="px-5 py-8 text-center text-sm text-muted-foreground">
                Activity could not be loaded.
              </li>
            )}
            {o && o.recentActivity.length === 0 && (
              <li className="px-5 py-8 text-center text-sm text-muted-foreground">
                No activity yet.
              </li>
            )}
            {overview.isLoading && (
              <li>
                <ListSkeleton rows={6} />
              </li>
            )}
          </ul>
        </section>
      </div>

      {creating && (
        <CreateOrganizationForm
          onClose={() => setCreating(false)}
          onCreated={(result) => {
            setCreating(false)
            if (result.firstAdmin)
              setInvitation({ invitation: result.firstAdmin, organizationId: result.id })
            else navigate(`/admin/organizations/${result.id}`)
          }}
        />
      )}
      {invitation && (
        <InvitationDialog
          invitation={invitation.invitation}
          onClose={() => {
            navigate(`/admin/organizations/${invitation.organizationId}`)
            setInvitation(null)
          }}
        />
      )}
    </>
  )
}
