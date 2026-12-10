import { KeyRound, LogOut, Mail, PlugZap, ShieldCheck, ShieldOff, UserPlus } from 'lucide-react'
import { useState } from 'react'
import type { ReactNode } from 'react'
import { ErrorState, LoadingState } from '../../components/feedback/States'
import { Badge } from '../../components/ui/Badge'
import { USER_STATUS_LABELS } from './api'
import { apiMessage, formatDateTime, isEmail } from './format'
import { InvitationDialog } from './forms'
import { IdentityDialog } from './IdentityDialog'
import {
  useAddSuperAdmin,
  useEndSession,
  useIntegrations,
  useReissuePassword,
  useSendTestEmail,
  useSetSuperAdminDisabled,
  useSuperAdmins,
  useTestProvider,
} from './security-api'
import type { Provider, SuperAdmin, SuperAdminInvitation, TestResult } from './security-api'
import { Section } from './settings'
import { deviceLabel } from './settings-form'
import { ConfirmModal, Field, fieldClass, RowButton, StatusBadge } from './ui'

// The Providers & e-mail and Super Admins tabs of CPanel → Platform settings.

// ── Providers & e-mail ────────────────────────────────────────────────────────────────────────────────

export function IntegrationsTab() {
  const { data, error, refetch } = useIntegrations()
  if (error && !data) return <ErrorState error={error} onRetry={() => void refetch()} />
  if (!data) return <LoadingState label="Loading providers…" />
  return (
    <>
      <p className="mb-4 max-w-3xl text-[13px] leading-relaxed text-muted-foreground">
        Outside services SolvoSky uses. Keys are kept in the server’s secrets and are never shown or
        changed here. This page reads the API server’s keys: if scans run on a separate Worker, give
        it the same ones.
      </p>
      <Section title="Data providers">
        {data.providers.map((provider) => (
          <ProviderRow key={provider.code} provider={provider} />
        ))}
      </Section>
      <Section title="E-mail">
        <EmailRow email={data.email} />
      </Section>
    </>
  )
}

/** "Key set" until a test was run; then what the test found. */
function connectionStatus(configured: boolean, result: TestResult | undefined) {
  if (!configured) return <Badge tone="neutral">Not set</Badge>
  if (!result) return <Badge tone="info">Key set</Badge>
  return result.ok ? <Badge tone="success">Connected</Badge> : <Badge tone="danger">Error</Badge>
}

function TestRow({
  title,
  status,
  details,
  result,
  error,
  button,
}: {
  title: string
  status: ReactNode
  details: ReactNode
  result?: TestResult
  error: unknown
  button: ReactNode
}) {
  return (
    <div className="flex flex-wrap items-center justify-between gap-x-8 gap-y-2 px-5 py-4">
      <div className="min-w-0 flex-1 basis-72">
        <div className="flex flex-wrap items-center gap-2.5">
          <h3 className="text-[13px] font-semibold">{title}</h3>
          {status}
        </div>
        <div className="mt-0.5 text-xs leading-relaxed text-muted-foreground">{details}</div>
        <p role="status" className="text-xs">
          {error ? (
            <span className="mt-1 block text-critical">{apiMessage(error)}</span>
          ) : (
            result && (
              <span className={`mt-1 block ${result.ok ? 'text-emerald' : 'text-critical'}`}>
                {result.message}
              </span>
            )
          )}
        </p>
      </div>
      {button}
    </div>
  )
}

function ProviderRow({ provider }: { provider: Provider }) {
  const test = useTestProvider()
  return (
    <TestRow
      title={provider.name}
      status={connectionStatus(provider.configured, test.data)}
      details={
        <>
          {provider.usedFor}
          {!provider.configured && (
            <>
              . Server setting: <code className="font-mono text-[11px]">{provider.setting}</code>
            </>
          )}
        </>
      }
      result={test.data}
      error={test.error}
      button={
        <RowButton
          disabled={!provider.configured || test.isPending}
          aria-label={`Test connection to ${provider.name}`}
          onClick={() => test.mutate(provider.code)}
        >
          <PlugZap className="size-3.5" aria-hidden="true" />
          {test.isPending ? 'Testing…' : 'Test connection'}
        </RowButton>
      }
    />
  )
}

function EmailRow({
  email,
}: {
  email: { enabled: boolean; transport: string; fromAddress: string }
}) {
  const test = useSendTestEmail()
  return (
    <TestRow
      title="Sending e-mail"
      status={
        <Badge tone={email.enabled ? 'success' : 'neutral'}>{email.enabled ? 'On' : 'Off'}</Badge>
      }
      details={
        email.enabled
          ? `Through ${email.transport}, from ${email.fromAddress}. The test goes to your own address.`
          : 'Invitations show the temporary password once instead of being e-mailed.'
      }
      result={test.data}
      error={test.error}
      button={
        <RowButton disabled={!email.enabled || test.isPending} onClick={() => test.mutate()}>
          <Mail className="size-3.5" aria-hidden="true" />
          {test.isPending ? 'Sending…' : 'Send test e-mail'}
        </RowButton>
      }
    />
  )
}

// ── Super Admins ──────────────────────────────────────────────────────────────────────────────────────

type Dialog =
  | { kind: 'add' }
  | { kind: 'disable' | 'reactivate' | 'password'; account: SuperAdmin }
  | { kind: 'session'; account: SuperAdmin; sessionId: string; device: string }

export function SuperAdminsTab() {
  const { data, error, refetch } = useSuperAdmins()
  const endSession = useEndSession()
  const [dialog, setDialog] = useState<Dialog | null>(null)
  const [invitation, setInvitation] = useState<SuperAdminInvitation | null>(null)

  if (error && !data) return <ErrorState error={error} onRetry={() => void refetch()} />
  if (!data) return <LoadingState label="Loading Super Admins…" />

  const close = () => setDialog(null)

  return (
    <>
      <div className="mb-4 flex flex-wrap items-start justify-between gap-4">
        <p className="max-w-3xl text-[13px] leading-relaxed text-muted-foreground">
          Super Admins can see and change every organization. Adding or disabling one asks for your
          password and authenticator code.
        </p>
        <RowButton tone="primary" onClick={() => setDialog({ kind: 'add' })}>
          <UserPlus className="size-3.5" aria-hidden="true" />
          Add Super Admin
        </RowButton>
      </div>
      {endSession.error && (
        <p
          role="alert"
          className="mb-4 rounded-lg border border-critical/30 bg-critical/10 px-3 py-2 text-xs text-critical"
        >
          {apiMessage(endSession.error)}
        </p>
      )}
      <ul className="space-y-4">
        {data.map((account) => (
          <li key={account.id} className="panel overflow-hidden">
            <AccountHeader account={account} onAction={(kind) => setDialog({ kind, account })} />
            <Sessions
              account={account}
              busy={endSession.isPending}
              onEnd={(sessionId, device) =>
                setDialog({ kind: 'session', account, sessionId, device })
              }
            />
          </li>
        ))}
      </ul>

      {dialog?.kind === 'add' && <AddDialog onClose={close} onAdded={setInvitation} />}
      {(dialog?.kind === 'disable' || dialog?.kind === 'reactivate') && (
        <AccessDialog
          account={dialog.account}
          disable={dialog.kind === 'disable'}
          onClose={close}
        />
      )}
      {dialog?.kind === 'password' && (
        <PasswordDialog account={dialog.account} onClose={close} onIssued={setInvitation} />
      )}
      {dialog?.kind === 'session' && (
        <ConfirmModal
          title="End this session?"
          message={`${dialog.account.name} is signed out on ${dialog.device} at once and has to sign in again there.`}
          confirmLabel="End session"
          onConfirm={() =>
            endSession.mutate({ id: dialog.account.id, sessionId: dialog.sessionId })
          }
          onClose={close}
        />
      )}
      {invitation && (
        <InvitationDialog
          invitation={invitation}
          loginPath="/admin/login"
          onClose={() => setInvitation(null)}
        />
      )}
    </>
  )
}

function AccountHeader({
  account,
  onAction,
}: {
  account: SuperAdmin
  onAction: (kind: 'disable' | 'reactivate' | 'password') => void
}) {
  const disabled = account.status === 'Disabled'
  const waiting = account.status === 'PendingInvitation' || account.status === 'SetupPending'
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
        {waiting && (
          <RowButton
            aria-label={`New temporary password for ${account.name}`}
            onClick={() => onAction('password')}
          >
            <KeyRound className="size-3.5" aria-hidden="true" />
            New temporary password
          </RowButton>
        )}
        {disabled ? (
          <RowButton
            aria-label={`Reactivate ${account.name}`}
            onClick={() => onAction('reactivate')}
          >
            Reactivate
          </RowButton>
        ) : (
          !account.isYou && (
            <RowButton
              tone="danger"
              aria-label={`Disable ${account.name}`}
              onClick={() => onAction('disable')}
            >
              Disable
            </RowButton>
          )
        )}
      </div>
    </div>
  )
}

function Sessions({
  account,
  busy,
  onEnd,
}: {
  account: SuperAdmin
  busy: boolean
  onEnd: (sessionId: string, device: string) => void
}) {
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
                {session.ipAddress ?? 'Unknown address'} · signed in{' '}
                {formatDateTime(session.startedAt)} · last active{' '}
                {formatDateTime(session.lastSeenAt)}
              </p>
            </div>
            {!session.isCurrent && (
              <RowButton
                disabled={busy}
                aria-label={`End session of ${account.name} on ${device}`}
                onClick={() => onEnd(session.id, device)}
              >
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

function AddDialog({
  onClose,
  onAdded,
}: {
  onClose: () => void
  onAdded: (invitation: SuperAdminInvitation) => void
}) {
  const add = useAddSuperAdmin()
  const [name, setName] = useState('')
  const [email, setEmail] = useState('')
  return (
    <IdentityDialog
      title="Add Super Admin"
      message="This person gets full access to every organization. You receive a one-time temporary password to hand over yourself; it is not e-mailed."
      submitLabel="Add Super Admin"
      check={() =>
        name.trim().length < 2
          ? 'Enter the full name.'
          : isEmail(email.trim())
            ? null
            : 'Enter a valid e-mail address.'
      }
      action={async (identity) =>
        onAdded(
          await add.mutateAsync({
            name: name.trim(),
            email: email.trim().toLowerCase(),
            ...identity,
          }),
        )
      }
      onClose={onClose}
    >
      <div className="grid gap-3 sm:grid-cols-2">
        <Field label="Full name">
          <input
            className={fieldClass}
            value={name}
            maxLength={100}
            autoFocus
            autoComplete="off"
            onChange={(e) => setName(e.target.value)}
          />
        </Field>
        <Field label="E-mail address">
          <input
            type="email"
            className={fieldClass}
            value={email}
            maxLength={254}
            autoComplete="off"
            onChange={(e) => setEmail(e.target.value)}
          />
        </Field>
      </div>
    </IdentityDialog>
  )
}

function AccessDialog({
  account,
  disable,
  onClose,
}: {
  account: SuperAdmin
  disable: boolean
  onClose: () => void
}) {
  const setDisabled = useSetSuperAdminDisabled()
  return (
    <IdentityDialog
      title={disable ? `Disable ${account.name}?` : `Reactivate ${account.name}?`}
      message={
        disable
          ? 'They can no longer sign in, and all their sessions end at once. You can reactivate the account later.'
          : 'They can sign in again with full access to every organization.'
      }
      submitLabel={disable ? 'Disable account' : 'Reactivate account'}
      action={(identity) => setDisabled.mutateAsync({ id: account.id, disable, ...identity })}
      onClose={onClose}
    />
  )
}

function PasswordDialog({
  account,
  onClose,
  onIssued,
}: {
  account: SuperAdmin
  onClose: () => void
  onIssued: (invitation: SuperAdminInvitation) => void
}) {
  const reissue = useReissuePassword()
  return (
    <IdentityDialog
      title="New temporary password?"
      message={`The previous temporary password of ${account.name} stops working at once.`}
      submitLabel="Create password"
      action={async (identity) =>
        onIssued(await reissue.mutateAsync({ id: account.id, ...identity }))
      }
      onClose={onClose}
    />
  )
}
