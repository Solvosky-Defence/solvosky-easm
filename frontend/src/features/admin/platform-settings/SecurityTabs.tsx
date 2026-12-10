import { KeyRound, LogOut, Mail, PlugZap, ShieldCheck, ShieldOff, UserPlus } from 'lucide-react'
import type { ReactNode } from 'react'
import { Badge } from '../../../components/ui/Badge'
import { USER_STATUS_LABELS } from '../api'
import { formatDateTime } from '../format'
import { RowButton, StatusBadge } from '../ui'
import { exampleProviders, exampleSuperAdmins } from './example-data'
import type { SuperAdmin } from './example-data'
import { deviceLabel } from './form-rules'
import { Section } from './MainTabs'

// TEMPLATE of the Providers and e-mail and Super Admins tabs: example data and switched-off buttons. No API, no keys
// and no real accounts (docs/platform-settings.md).

// ── Providers and e-mail ──────────────────────────────────────────────────────────────────────────────

export function IntegrationsTab() {
  return (
    <>
      <p className="mb-4 max-w-3xl text-[13px] leading-relaxed text-muted-foreground">
        Outside services SolvoSky uses. Keys are kept in the server’s secrets and are never shown or
        changed here.
      </p>
      <Section title="Data providers">
        {exampleProviders.map((provider) => (
          <TestRow
            key={provider.code}
            title={provider.name}
            details={provider.usedFor}
            button={
              <RowButton disabled aria-label={`Test connection to ${provider.name}`}>
                <PlugZap className="size-3.5" aria-hidden="true" />
                Test connection
              </RowButton>
            }
          />
        ))}
      </Section>
      <Section title="E-mail">
        <TestRow
          title="Sending e-mail"
          details="Shows how e-mail is sent and from which address. The test goes to your own address."
          button={
            <RowButton disabled>
              <Mail className="size-3.5" aria-hidden="true" />
              Send test e-mail
            </RowButton>
          }
        />
      </Section>
    </>
  )
}

function TestRow({
  title,
  details,
  button,
}: {
  title: string
  details: string
  button: ReactNode
}) {
  return (
    <div className="flex flex-wrap items-center justify-between gap-x-8 gap-y-2 px-5 py-4">
      <div className="min-w-0 flex-1 basis-72">
        <div className="flex flex-wrap items-center gap-2.5">
          <h3 className="text-[13px] font-semibold">{title}</h3>
          <Badge tone="neutral">Not checked</Badge>
        </div>
        <p className="mt-0.5 text-xs leading-relaxed text-muted-foreground">{details}</p>
      </div>
      {button}
    </div>
  )
}

// ── Super Admins ──────────────────────────────────────────────────────────────────────────────────────

export function SuperAdminsTab() {
  return (
    <>
      <div className="mb-4 flex flex-wrap items-start justify-between gap-4">
        <p className="max-w-3xl text-[13px] leading-relaxed text-muted-foreground">
          Super Admins can see and change every organization. The people below are examples, not
          real accounts.
        </p>
        <RowButton tone="primary" disabled>
          <UserPlus className="size-3.5" aria-hidden="true" />
          Add Super Admin
        </RowButton>
      </div>
      <ul className="space-y-4">
        {exampleSuperAdmins.map((account) => (
          <li key={account.id} className="panel overflow-hidden">
            <AccountHeader account={account} />
            <Sessions account={account} />
          </li>
        ))}
      </ul>
    </>
  )
}

function AccountHeader({ account }: { account: SuperAdmin }) {
  return (
    <div className="flex flex-wrap items-center justify-between gap-4 px-5 py-4">
      <div className="min-w-0">
        <div className="flex flex-wrap items-center gap-2">
          <h2 className="text-sm font-bold">{account.name}</h2>
          {account.isYou && <span className="text-xs text-muted-foreground">(you)</span>}
          <StatusBadge status={USER_STATUS_LABELS[account.status]} />
          <span
            className={`inline-flex items-center gap-1 text-xs ${account.hasMfa ? 'text-emerald' : 'text-amber'}`}
          >
            {account.hasMfa ? (
              <ShieldCheck className="size-3.5" aria-hidden="true" />
            ) : (
              <ShieldOff className="size-3.5" aria-hidden="true" />
            )}
            {account.hasMfa ? 'Two-step verification on' : 'Two-step verification not set up'}
          </span>
        </div>
        <p className="mt-0.5 text-xs break-all text-muted-foreground">
          {account.email} ·{' '}
          {account.lastSignInAt
            ? `last sign-in ${formatDateTime(account.lastSignInAt)}`
            : 'never signed in'}
        </p>
      </div>
      <div className="flex flex-wrap gap-2">
        {account.status === 'PendingInvitation' && (
          <RowButton disabled aria-label={`New temporary password for ${account.name}`}>
            <KeyRound className="size-3.5" aria-hidden="true" />
            New temporary password
          </RowButton>
        )}
        {!account.isYou && (
          <RowButton tone="danger" disabled aria-label={`Disable ${account.name}`}>
            Disable
          </RowButton>
        )}
      </div>
    </div>
  )
}

function Sessions({ account }: { account: SuperAdmin }) {
  if (account.sessions.length === 0) {
    return (
      <p className="border-t border-border px-5 py-3 text-xs text-muted-foreground">
        No active sessions
      </p>
    )
  }
  return (
    <ul className="divide-y divide-border border-t border-border bg-surface-2/50">
      {account.sessions.map((session) => {
        const device = deviceLabel(session.userAgent)
        return (
          <li key={session.id} className="flex items-center justify-between gap-4 px-5 py-2.5">
            <div className="min-w-0 text-xs">
              <p className="font-medium">
                {device}
                {session.isCurrent && (
                  <span className="ml-2 font-normal text-emerald">This session</span>
                )}
              </p>
              <p className="mt-0.5 text-muted-foreground">
                {session.ipAddress} · signed in {formatDateTime(session.startedAt)} · last active{' '}
                {formatDateTime(session.lastSeenAt)}
              </p>
            </div>
            {!session.isCurrent && (
              <RowButton disabled aria-label={`End session of ${account.name} on ${device}`}>
                <LogOut className="size-3.5" aria-hidden="true" />
                End session
              </RowButton>
            )}
          </li>
        )
      })}
    </ul>
  )
}
