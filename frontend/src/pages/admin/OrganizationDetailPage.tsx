import { ArrowLeft, Ban, Pause, Pencil, Play, Plus, RefreshCw } from 'lucide-react'
import { useState } from 'react'
import type { ReactNode } from 'react'
import { Link, useParams, useSearchParams } from 'react-router'
import { EmptyState, ErrorState } from '../../components/feedback/States'
import { DetailPageSkeleton } from '../../components/ui/Skeleton'
import { toApiError } from '../../lib/api/errors'
import { StatCard } from '../../components/ui/StatCard'
import { AdminTable } from '../../features/admin/AdminTable'
import type { AdminColumn } from '../../features/admin/AdminTable'
import {
  ACTION_LABELS,
  TERM_LABELS,
  useModuleSettings,
  useOrganization,
  useSetOrganizationSuspended,
  useSetScanMode,
  useSetScanning,
  useSetSubscriptionPaused,
  useStartScan,
  useSubscriptionHistory,
} from '../../features/admin/api'
import type {
  Invitation,
  OrganizationDetail,
  ScanMode,
  SubscriptionEvent,
} from '../../features/admin/api'
import {
  apiMessage,
  formatDate,
  formatDateTime,
  formatMoney,
  remainingLabel,
} from '../../features/admin/format'
import {
  EditOrganizationForm,
  IdentifierForm,
  InvitationDialog,
  SubscriptionForm,
  UserForm,
} from '../../features/admin/forms'
import { ScansTable } from '../../features/admin/scans'
import {
  ActionError,
  ActivityTable,
  IdentifiersTable,
  UsersTable,
} from '../../features/admin/tables'
import {
  AdminHeading,
  ConfirmModal,
  Help,
  PlanPill,
  RowButton,
  Stacked,
  StatusBadge,
  TabBar,
  fieldClass,
} from '../../features/admin/ui'
import { useModuleOptions } from '../../features/admin/use-module-options'

const TABS = ['users', 'identifiers', 'subscription', 'modules', 'activity', 'history'] as const
type Tab = (typeof TABS)[number]

/** One organization (SRS FR-ADM-ORG-04): users, identifiers, subscription, modules & scanning, activity and history. */
export function OrganizationDetailPage() {
  const { orgId } = useParams()
  const [search, setSearch] = useSearchParams()
  const { data: org, isLoading, error, refetch } = useOrganization(orgId)
  const suspend = useSetOrganizationSuspended()
  const [dialog, setDialog] = useState<
    'edit' | 'user' | 'identifier' | 'manage' | 'renew' | 'suspend' | null
  >(null)
  const [invitation, setInvitation] = useState<Invitation | null>(null)
  const [actionError, setActionError] = useState<string | null>(null)

  if (isLoading) return <DetailPageSkeleton />
  if (error || !org) {
    return error && toApiError(error).status !== 404 ? (
      <ErrorState error={error} onRetry={() => void refetch()} />
    ) : (
      <EmptyState
        title="Organization not found"
        description="It may have been deleted."
        action={
          <Link
            to="/admin/organizations"
            className="text-sm font-semibold text-primary hover:underline"
          >
            ← All organizations
          </Link>
        }
      />
    )
  }

  const requested = search.get('tab') as Tab | null
  const tab: Tab = requested && TABS.includes(requested) ? requested : 'users'
  const setTab = (next: Tab) => setSearch(next === 'users' ? {} : { tab: next }, { replace: true })
  const suspended = org.organizationStatus === 'Suspended'

  return (
    <>
      <Link
        to="/admin/organizations"
        className="mb-3 inline-flex items-center gap-1.5 text-[13px] font-semibold text-primary hover:underline"
      >
        <ArrowLeft className="size-3.5" aria-hidden="true" /> All organizations
      </Link>

      <AdminHeading
        eyebrow="Organization management"
        title={org.name}
        description={
          <span className="inline-flex flex-wrap items-center gap-2">
            <span className="font-mono text-[12px]">{org.reference}</span>·
            <PlanPill plan={org.plan} />·<StatusBadge status={org.status} />
            {org.rootDomain && <span className="text-[12px]">· {org.rootDomain}</span>}
          </span>
        }
        actions={
          <>
            <RowButton
              className="h-10 px-4 text-[13px]"
              tone={suspended ? 'default' : 'danger'}
              onClick={() =>
                suspended
                  ? suspend.mutate(
                      { id: org.id, suspend: false },
                      { onError: (e) => setActionError(apiMessage(e)) },
                    )
                  : setDialog('suspend')
              }
            >
              <Ban className="size-3.5" aria-hidden="true" /> {suspended ? 'Reactivate' : 'Suspend'}
            </RowButton>
            <RowButton className="h-10 px-4 text-[13px]" onClick={() => setDialog('edit')}>
              <Pencil className="size-3.5" aria-hidden="true" /> Edit organization
            </RowButton>
          </>
        }
      />

      <ActionError message={actionError} onClose={() => setActionError(null)} />

      <div className="mb-6 grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <StatCard
          label="Identifiers"
          value={`${org.usage.identifiers} / ${org.allowances.identifiers}`}
          description="In use / allowed"
          accent="violet"
        />
        <StatCard
          label="Org Admins"
          value={`${org.usage.orgAdmins} / ${org.allowances.orgAdmins}`}
          description="Active or invited / allowed"
          accent="cyan"
        />
        <StatCard
          label="Analysts"
          value={`${org.usage.analysts} / ${org.allowances.analysts}`}
          description="Active or invited / allowed"
          accent="emerald"
        />
        <StatCard
          label="Subscription"
          value={org.status}
          description={`${remainingLabel(org.daysRemaining)} · ${formatMoney(org.amount)}`}
          accent={
            org.daysRemaining < 0 ? 'critical' : org.daysRemaining <= 30 ? 'amber' : 'primary'
          }
        />
      </div>

      <TabBar<Tab>
        active={tab}
        onChange={setTab}
        tabs={[
          { key: 'users', label: `Users (${org.usage.orgAdmins + org.usage.analysts})` },
          { key: 'identifiers', label: `Identifiers (${org.usage.identifiers})` },
          { key: 'subscription', label: 'Subscription' },
          { key: 'modules', label: `Modules (${org.modules.length})` },
          { key: 'activity', label: 'Activity' },
          { key: 'history', label: 'Subscription history' },
        ]}
      />

      {tab === 'users' && (
        <UsersTable
          fixed={{ organizationId: org.id }}
          showOrg={false}
          title="Users"
          headerActions={
            <RowButton tone="primary" onClick={() => setDialog('user')}>
              <Plus className="size-3.5" aria-hidden="true" /> Add user
            </RowButton>
          }
        />
      )}

      {tab === 'identifiers' && (
        <IdentifiersTable
          fixed={{ organizationId: org.id }}
          showOrg={false}
          title="Identifiers"
          subtitle="Verify ownership before an identifier is scanned."
          headerActions={
            <RowButton tone="primary" onClick={() => setDialog('identifier')}>
              <Plus className="size-3.5" aria-hidden="true" /> Add identifiers
            </RowButton>
          }
        />
      )}

      {tab === 'subscription' && (
        <SubscriptionPanel
          org={org}
          onManage={() => setDialog('manage')}
          onRenew={() => setDialog('renew')}
          onError={setActionError}
        />
      )}
      {tab === 'modules' && (
        <div className="space-y-4">
          <ModulesPanel org={org} onError={setActionError} />
          <ScansTable
            fixed={{ organizationId: org.id }}
            showOrg={false}
            title="Scans"
            subtitle="Queued, running and finished scans of this organization. Refreshes while a scan runs."
          />
        </div>
      )}
      {tab === 'activity' && (
        <ActivityTable fixed={{ organizationId: org.id }} showOrg={false} title="Activity" />
      )}
      {tab === 'history' && <HistoryTable organizationId={org.id} />}

      {dialog === 'edit' && <EditOrganizationForm org={org} onClose={() => setDialog(null)} />}
      {dialog === 'user' && (
        <UserForm
          organizationId={org.id}
          onClose={() => setDialog(null)}
          onInvited={setInvitation}
        />
      )}
      {dialog === 'identifier' && (
        <IdentifierForm
          organizationId={org.id}
          remaining={Math.max(0, org.allowances.identifiers - org.usage.identifiers)}
          onClose={() => setDialog(null)}
        />
      )}
      {dialog === 'manage' && (
        <SubscriptionForm org={org} renewal={false} onClose={() => setDialog(null)} />
      )}
      {dialog === 'renew' && <SubscriptionForm org={org} renewal onClose={() => setDialog(null)} />}
      {dialog === 'suspend' && (
        <ConfirmModal
          title="Suspend organization?"
          message={
            <>
              Users of <b className="text-foreground">{org.name}</b> can no longer sign in and their
              sessions end. Scans stop. You can reactivate it at any time.
            </>
          }
          confirmLabel="Suspend organization"
          onConfirm={() =>
            suspend.mutate(
              { id: org.id, suspend: true },
              { onError: (e) => setActionError(apiMessage(e)) },
            )
          }
          onClose={() => setDialog(null)}
        />
      )}
      {invitation && (
        <InvitationDialog invitation={invitation} onClose={() => setInvitation(null)} />
      )}
    </>
  )
}

function SubscriptionPanel({
  org,
  onManage,
  onRenew,
  onError,
}: {
  org: OrganizationDetail
  onManage: () => void
  onRenew: () => void
  onError: (message: string) => void
}) {
  const pause = useSetSubscriptionPaused()
  const { nameOf } = useModuleOptions()
  const paused = org.subscriptionStatus === 'Paused'

  const item = (label: string, value: ReactNode) => (
    <div>
      <p className="text-[10px] font-semibold uppercase tracking-wider text-muted-foreground">
        {label}
      </p>
      <div className="mt-1 text-[15px] font-bold">{value}</div>
    </div>
  )

  return (
    <section className="panel overflow-hidden">
      <header className="flex flex-wrap items-center justify-between gap-3 border-b border-border px-5 py-4">
        <h2 className="text-[15px] font-bold">Subscription</h2>
        <div className="flex flex-wrap gap-2">
          <RowButton
            onClick={() =>
              pause.mutate(
                { id: org.id, pause: !paused },
                { onError: (e) => onError(apiMessage(e)) },
              )
            }
          >
            {paused ? (
              <Play className="size-3.5" aria-hidden="true" />
            ) : (
              <Pause className="size-3.5" aria-hidden="true" />
            )}
            {paused ? 'Resume subscription' : 'Pause subscription'}
          </RowButton>
          <RowButton onClick={onManage}>Manage plan &amp; modules</RowButton>
          <RowButton tone="primary" onClick={onRenew}>
            <RefreshCw className="size-3.5" aria-hidden="true" /> Renew subscription
          </RowButton>
        </div>
      </header>
      <div className="grid gap-5 px-5 py-5 sm:grid-cols-2 xl:grid-cols-4">
        {item('Plan', <PlanPill plan={org.plan} />)}
        {item('Duration', TERM_LABELS[org.term])}
        {item('Onboarded', formatDate(org.onboardedOn))}
        {item('Amount', formatMoney(org.amount))}
        {item('Start date', formatDate(org.startsOn))}
        {item('Expires on', formatDate(org.endsOn))}
        {item(
          'Remaining',
          <StatusBadge
            status={remainingLabel(org.daysRemaining)}
            className={
              org.daysRemaining < 0
                ? 'border-critical/30 bg-critical/12 text-critical'
                : org.daysRemaining <= 30
                  ? 'border-amber/30 bg-amber/12 text-amber'
                  : 'border-emerald/30 bg-emerald/12 text-emerald'
            }
          />,
        )}
        {item('Status', <StatusBadge status={org.status} />)}
      </div>
      <div className="border-t border-border px-5 py-4">
        <p className="mb-2 text-[10px] font-semibold uppercase tracking-wider text-muted-foreground">
          Selected modules
        </p>
        <div className="mb-2 flex flex-wrap gap-1.5">
          {org.modules.map((m) => (
            <span
              key={m}
              className="rounded-full border border-primary/30 bg-primary/8 px-3 py-1 text-[12px] font-medium text-primary"
            >
              {nameOf(m)}
            </span>
          ))}
          {org.modules.length === 0 && <Help>No modules selected.</Help>}
        </div>
        <Help>
          Pausing blocks new scans; the end date stays the same. A renewal keeps all users and
          identifiers.
        </Help>
      </div>
    </section>
  )
}

interface ModuleRow {
  code: string
  name: string
  mode: ScanMode
  lastRequestedAt?: string
}

function ModulesPanel({
  org,
  onError,
}: {
  org: OrganizationDetail
  onError: (message: string) => void
}) {
  const settings = useModuleSettings(org.id)
  const setScanning = useSetScanning()
  const setMode = useSetScanMode()
  const startScan = useStartScan()
  const [notice, setNotice] = useState<string | null>(null)
  // Modules whose "Scan now" request is in flight: only that row's button waits, the others stay usable.
  const [starting, setStarting] = useState<ReadonlySet<string>>(() => new Set())
  const markStarting = (code: string, on: boolean) =>
    setStarting((prev) => {
      const next = new Set(prev)
      if (on) next.add(code)
      else next.delete(code)
      return next
    })
  const { nameOf } = useModuleOptions()
  const fail = (e: unknown) => onError(apiMessage(e))

  const rows: ModuleRow[] = org.modules.map((code) => {
    const s = settings.data?.find((x) => x.moduleCode === code)
    return {
      code,
      name: nameOf(code),
      mode: s?.mode ?? 'Manual',
      lastRequestedAt: s?.lastRequestedAt,
    }
  })

  const columns: AdminColumn<ModuleRow>[] = [
    { key: 'module', header: 'Module', hideable: false, render: (m) => <b>{m.name}</b> },
    { key: 'status', header: 'Status', render: () => <StatusBadge status="Enabled" /> },
    {
      key: 'mode',
      header: 'Scan mode',
      render: (m) => (
        <select
          aria-label={`Scan mode for ${m.name}`}
          className={`${fieldClass} h-8 w-32 text-[12.5px]`}
          value={m.mode}
          onChange={(e) =>
            setMode.mutate(
              { id: org.id, moduleCode: m.code, mode: e.target.value as ScanMode },
              { onError: fail },
            )
          }
        >
          <option>Manual</option>
          <option>Auto</option>
        </select>
      ),
    },
    { key: 'last', header: 'Last Scan now', render: (m) => formatDateTime(m.lastRequestedAt) },
    {
      key: 'actions',
      header: 'Actions',
      hideable: false,
      render: (m) => (
        <RowButton
          tone="primary"
          disabled={!org.canScan || starting.has(m.code)}
          aria-busy={starting.has(m.code)}
          onClick={async () => {
            if (starting.has(m.code)) return
            setNotice(null)
            markStarting(m.code, true)
            try {
              // mutateAsync: each row gets its own result even when several rows are clicked quickly.
              const result = await startScan.mutateAsync({ id: org.id, moduleCode: m.code })
              setNotice(
                result.alreadyQueued
                  ? `A ${m.name} scan was already waiting; your request joined it.`
                  : `${m.name} scan queued. Progress is shown under Scans below.`,
              )
            } catch (e) {
              fail(e)
            } finally {
              markStarting(m.code, false)
            }
          }}
          title={org.canScan ? undefined : 'Scanning is paused or the subscription is not active'}
        >
          {starting.has(m.code) ? 'Queuing…' : 'Scan now'}
        </RowButton>
      ),
    },
  ]

  return (
    <AdminTable
      rows={rows}
      isLoading={settings.isLoading}
      columns={columns}
      rowKey={(m) => m.code}
      toolbar={false}
      minWidth={760}
      title="Modules & scan controls"
      subtitle={
        org.canScan
          ? (notice ??
            'Scanning enabled. Scans cover the verified identifiers of this organization; modules set to Auto are scanned daily.')
          : org.scanningEnabled
            ? 'Scans are blocked: the organization is suspended or the subscription is paused, expired or not started.'
            : 'Scanning is paused for this organization.'
      }
      headerActions={
        <RowButton
          onClick={() =>
            setScanning.mutate({ id: org.id, enabled: !org.scanningEnabled }, { onError: fail })
          }
        >
          {org.scanningEnabled ? (
            <Pause className="size-3.5" aria-hidden="true" />
          ) : (
            <Play className="size-3.5" aria-hidden="true" />
          )}
          {org.scanningEnabled ? 'Pause organization scanning' : 'Enable organization scanning'}
        </RowButton>
      }
      emptyTitle="No modules enabled"
      emptyDescription="Choose modules under Edit organization or Manage plan & modules."
    />
  )
}

function HistoryTable({ organizationId }: { organizationId: string }) {
  const history = useSubscriptionHistory(organizationId)
  const { nameOf } = useModuleOptions()
  const columns: AdminColumn<SubscriptionEvent>[] = [
    {
      key: 'at',
      header: 'Date / event',
      hideable: false,
      render: (h) => <Stacked main={formatDateTime(h.occurredAt)} sub={ACTION_LABELS[h.action]} />,
    },
    {
      key: 'plan',
      header: 'Plan / modules',
      render: (h) => (
        <Stacked main={h.plan} sub={h.modules.map(nameOf).join(', ') || 'No modules'} />
      ),
    },
    {
      key: 'period',
      header: 'Start → end',
      render: (h) => `${formatDate(h.startsOn)} → ${formatDate(h.endsOn)}`,
    },
    { key: 'amount', header: 'Amount', render: (h) => formatMoney(h.amount) },
    {
      key: 'allowances',
      header: 'Allowances',
      render: (h) =>
        `${h.allowances.orgAdmins} admin · ${h.allowances.analysts} analyst · ${h.allowances.identifiers} identifiers`,
    },
    { key: 'status', header: 'Status', render: (h) => <StatusBadge status={h.status} /> },
  ]
  return (
    <AdminTable
      rows={history.data}
      isLoading={history.isLoading}
      error={history.error}
      onRetry={() => void history.refetch()}
      columns={columns}
      rowKey={(h) => h.id}
      toolbar={false}
      minWidth={1000}
      title="Subscription history"
      subtitle="Every creation, renewal, change, pause and allowance change – append-only."
      emptyTitle="No history yet"
    />
  )
}
