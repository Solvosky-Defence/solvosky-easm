import { ExternalLink, Pause, Play, Plus, Trash2 } from 'lucide-react'
import { useState } from 'react'
import { useNavigate } from 'react-router'
import { AdminTable } from '../../features/admin/AdminTable'
import type { AdminColumn } from '../../features/admin/AdminTable'
import {
  useDeleteOrganization,
  useOrganizations,
  useSetSubscriptionPaused,
} from '../../features/admin/api'
import type { Invitation, OrganizationListItem } from '../../features/admin/api'
import {
  DISPLAY_STATUSES,
  PLANS,
  apiMessage,
  formatMoney,
  isDomain,
} from '../../features/admin/format'
import { CreateOrganizationForm, InvitationDialog } from '../../features/admin/forms'
import { ActionError } from '../../features/admin/tables'
import {
  AdminHeading,
  ConfirmModal,
  IconButton,
  PlanPill,
  RowButton,
  Stacked,
  StatusBadge,
} from '../../features/admin/ui'
import { useTableState } from '../../features/admin/use-table-state'

/** Organization directory (SRS 4.2): register and control tenants, their plans, allowances and status. */
export function OrganizationsPage() {
  const table = useTableState({ sort: 'name' })
  const { data, isLoading, isFetching, error, refetch } = useOrganizations(table.params)
  const pause = useSetSubscriptionPaused()
  const remove = useDeleteOrganization()
  const navigate = useNavigate()
  const [creating, setCreating] = useState(false)
  const [deleting, setDeleting] = useState<OrganizationListItem | null>(null)
  const [invitation, setInvitation] = useState<{
    invitation: Invitation
    organizationId: string
  } | null>(null)
  const [actionError, setActionError] = useState<string | null>(null)
  const onError = (e: unknown) => setActionError(apiMessage(e))

  const columns: AdminColumn<OrganizationListItem>[] = [
    {
      key: 'id',
      header: 'Org ID',
      render: (o) => <span className="font-mono text-[12px]">{o.reference ?? '—'}</span>,
    },
    {
      key: 'org',
      header: 'Organization',
      hideable: false,
      render: (o) => (
        <Stacked
          main={<b>{o.name}</b>}
          sub={`${o.rootDomain ?? 'No root domain'} · ${o.moduleCount} enabled modules`}
        />
      ),
    },
    { key: 'plan', header: 'Plan', render: (o) => <PlanPill plan={o.plan} /> },
    {
      key: 'amount',
      header: 'Amount (INR)',
      render: (o) => <span className="tabular-nums">{formatMoney(o.amount)}</span>,
    },
    {
      key: 'users',
      header: 'Users / allowed',
      render: (o) => (
        <Stacked
          main={`${o.usage.orgAdmins + o.usage.analysts} / ${o.allowances.orgAdmins + o.allowances.analysts}`}
          sub={`${o.usage.orgAdmins}/${o.allowances.orgAdmins} admin · ${o.usage.analysts}/${o.allowances.analysts} analyst`}
        />
      ),
    },
    {
      key: 'ids',
      header: 'Identifiers',
      render: (o) => `${o.usage.identifiers} / ${o.allowances.identifiers}`,
    },
    { key: 'status', header: 'Status', render: (o) => <StatusBadge status={o.status} /> },
    {
      key: 'actions',
      header: 'Actions',
      hideable: false,
      render: (o) => {
        const paused = o.subscriptionStatus === 'Paused'
        return (
          <div className="flex items-center gap-1.5">
            <RowButton onClick={() => navigate(`/admin/organizations/${o.id}`)}>Manage</RowButton>
            {o.rootDomain && isDomain(o.rootDomain) ? (
              <a
                href={`https://${o.rootDomain}`}
                target="_blank"
                rel="noopener noreferrer"
                title={`Open ${o.rootDomain}`}
                aria-label={`Open ${o.rootDomain} in a new tab`}
                className="grid size-8 place-items-center rounded-full border border-border bg-surface text-muted-foreground hover:border-primary/40 hover:text-primary"
              >
                <ExternalLink className="size-3.5" aria-hidden="true" />
              </a>
            ) : (
              <IconButton disabled aria-label="No root domain" title="No root domain">
                <ExternalLink className="size-3.5" aria-hidden="true" />
              </IconButton>
            )}
            <IconButton
              aria-label={`${paused ? 'Resume' : 'Pause'} subscription of ${o.name}`}
              title={paused ? 'Resume subscription' : 'Pause subscription'}
              onClick={() => pause.mutate({ id: o.id, pause: !paused }, { onError })}
            >
              {paused ? (
                <Play className="size-3.5" aria-hidden="true" />
              ) : (
                <Pause className="size-3.5" aria-hidden="true" />
              )}
            </IconButton>
            <IconButton
              aria-label={`Delete ${o.name}`}
              title="Delete"
              className="hover:border-critical/40 hover:text-critical"
              onClick={() => setDeleting(o)}
            >
              <Trash2 className="size-3.5" aria-hidden="true" />
            </IconButton>
          </div>
        )
      },
    },
  ]

  return (
    <>
      <AdminHeading
        eyebrow="Organization management"
        title="Organizations"
        description="Register and control enterprise tenants, their domains, module subscriptions and seat quotas."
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

      <ActionError message={actionError} onClose={() => setActionError(null)} />
      <AdminTable
        rows={data?.items}
        total={data?.totalCount}
        table={table}
        isLoading={isLoading || isFetching}
        error={error}
        onRetry={() => void refetch()}
        columns={columns}
        rowKey={(o) => o.id}
        serial
        searchPlaceholder="Search by name, root domain or ID…"
        filters={[
          { key: 'plan', label: 'Plan', options: PLANS },
          { key: 'status', label: 'Status', options: DISPLAY_STATUSES },
        ]}
        minWidth={1160}
        emptyTitle="No organizations yet"
        emptyDescription="Add the first organization to start onboarding a customer."
      />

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
      {deleting && (
        <ConfirmModal
          title="Delete organization?"
          message={
            <>
              <b className="text-foreground">{deleting.name}</b> is hidden from the platform and all
              its users are disabled. Its history and audit log are kept.
            </>
          }
          confirmLabel="Delete organization"
          onConfirm={() => remove.mutate(deleting.id, { onError })}
          onClose={() => setDeleting(null)}
        />
      )}
    </>
  )
}
