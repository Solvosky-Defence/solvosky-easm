import { Check, Copy, Mail, Plus, TriangleAlert, X } from 'lucide-react'
import { useState } from 'react'
import {
  ROLE_LABELS,
  TAKEDOWN_STATUS_LABELS,
  TERM_LABELS,
  useAddIdentifiers,
  useChangeSubscription,
  useCreateOrganization,
  useCreateUser,
  useFileTakedown,
  useIdentifierTypes,
  useOrganizations,
  useRenewSubscription,
  useReviewIdentifier,
  useUpdateOrganization,
  useUpdateTakedown,
  useUpdateUser,
} from './api'
import type {
  AdminUser,
  Allowances,
  Identifier,
  IdentifierInput,
  Invitation,
  OrganizationDetail,
  PlanTier,
  SubscriptionStatus,
  SubscriptionTerm,
  Takedown,
  TakedownPriority,
  TakedownStatus,
  UserRole,
} from './api'
import {
  PLANS,
  PLAN_DEFAULTS,
  apiMessage,
  checkIdentifier,
  formatDate,
  formatDateTime,
  identifierPlaceholder,
  isEmail,
  termEnd,
  todayIso,
} from './format'
import { Field, Help, Modal, RowButton, StatusBadge, fieldClass } from './ui'
import { useModuleOptions } from './use-module-options'

// Create / edit dialogs for the CPanel. Quick checks here; the API validates and enforces every rule and its
// error message is shown as returned.

const TERMS: SubscriptionTerm[] = ['Trial', 'OneYear', 'ThreeYears', 'Custom']
const SUBSCRIPTION_STATUSES: SubscriptionStatus[] = [
  'Active',
  'Trial',
  'Paused',
  'Expired',
  'Cancelled',
]

// ── Shared pieces ─────────────────────────────────────────────────────────────────────────────────────

function ModuleChecklist({
  value,
  onChange,
}: {
  value: string[]
  onChange: (modules: string[]) => void
}) {
  const { options, isLoading } = useModuleOptions()
  const all = options.length > 0 && options.every((o) => value.includes(o.code))

  return (
    <fieldset className="space-y-2">
      <div className="flex items-center justify-between">
        <legend className="text-xs font-semibold">Enabled modules</legend>
        <RowButton
          onClick={() => onChange(all ? [] : options.map((o) => o.code))}
          disabled={!options.length}
        >
          {all ? 'Clear all' : 'Select all'}
        </RowButton>
      </div>
      {isLoading ? (
        <Help>Loading modules…</Help>
      ) : options.length === 0 ? (
        <Help>The module catalogue could not be loaded. Check that the API is running.</Help>
      ) : (
        <div className="grid grid-cols-2 gap-2 sm:grid-cols-3">
          {options.map((o) => (
            <label
              key={o.code}
              className="flex items-center gap-2 rounded-lg border border-border bg-surface px-3 py-2 text-[13px] has-[:checked]:border-primary/50 has-[:checked]:bg-primary/8"
            >
              <input
                type="checkbox"
                className="accent-primary"
                checked={value.includes(o.code)}
                onChange={(e) =>
                  onChange(
                    e.target.checked ? [...value, o.code] : value.filter((c) => c !== o.code),
                  )
                }
              />
              <span className="min-w-0 truncate">{o.name}</span>
              {o.status === 'ComingSoon' && (
                <span className="ml-auto text-[9px] font-semibold uppercase text-muted-foreground">
                  Soon
                </span>
              )}
            </label>
          ))}
        </div>
      )}
      <Help>Only selected modules appear in the organization's workspace.</Help>
    </fieldset>
  )
}

interface Period {
  term: SubscriptionTerm
  start: string
  end: string
  amount: string
}

function PeriodFields({ value, onChange }: { value: Period; onChange: (p: Period) => void }) {
  const set = (changes: Partial<Period>) => {
    const next = { ...value, ...changes }
    if (next.term !== 'Custom') next.end = termEnd(next.start, next.term)
    if (next.term === 'Trial') next.amount = '0'
    onChange(next)
  }

  return (
    <div className="grid gap-3 sm:grid-cols-2">
      <Field label="Subscription duration" className="sm:col-span-2">
        <select
          className={fieldClass}
          value={value.term}
          onChange={(e) => set({ term: e.target.value as SubscriptionTerm })}
        >
          {TERMS.map((t) => (
            <option key={t} value={t}>
              {TERM_LABELS[t]}
            </option>
          ))}
        </select>
      </Field>
      <Field label="Start date">
        <input
          type="date"
          className={fieldClass}
          value={value.start}
          onChange={(e) => set({ start: e.target.value })}
        />
      </Field>
      <Field label="End date" hint={value.term !== 'Custom' ? 'Set by the duration' : undefined}>
        <input
          type="date"
          className={fieldClass}
          value={value.end}
          readOnly={value.term !== 'Custom'}
          onChange={(e) => set({ end: e.target.value })}
        />
      </Field>
      <Field
        label="Subscription amount (INR)"
        className="sm:col-span-2"
        hint="Amount for this term. No payment is collected here."
      >
        <input
          type="number"
          min="0"
          step="0.01"
          inputMode="decimal"
          className={fieldClass}
          value={value.amount}
          readOnly={value.term === 'Trial'}
          onChange={(e) => set({ amount: e.target.value })}
        />
      </Field>
    </div>
  )
}

function periodProblem(p: Period): string | null {
  if (!p.start || (p.term === 'Custom' && !p.end)) return 'Enter the start and end dates.'
  if (p.end && p.end <= p.start) return 'The end date must be after the start date.'
  const amount = Number(p.amount)
  if (p.amount.trim() === '' || !Number.isFinite(amount) || amount < 0)
    return 'Enter an amount of 0 or more.'
  return null
}

const periodBody = (p: Period) => ({
  term: p.term,
  startsOn: p.start,
  endsOn: p.term === 'Custom' ? p.end : undefined,
  amount: Number(p.amount),
})

function AllowanceFields({
  value,
  onChange,
}: {
  value: Allowances
  onChange: (a: Allowances) => void
}) {
  const field = (key: keyof Allowances, label: string) => (
    <Field label={label}>
      <input
        type="number"
        min={key === 'analysts' ? 0 : 1}
        max={100000}
        step={1}
        className={fieldClass}
        value={value[key]}
        onChange={(e) => onChange({ ...value, [key]: Math.trunc(Number(e.target.value)) })}
      />
    </Field>
  )
  return (
    <div className="grid gap-3 sm:grid-cols-3">
      {field('orgAdmins', 'Org Admins allowed')}
      {field('analysts', 'Analysts allowed')}
      {field('identifiers', 'Identifiers allowed')}
    </div>
  )
}

function IdentifierEditor({
  items,
  onChange,
  limit,
}: {
  items: IdentifierInput[]
  onChange: (items: IdentifierInput[]) => void
  limit: number
}) {
  const { data: types = [], isLoading } = useIdentifierTypes()
  const [typeCode, setTypeCode] = useState('')
  const [value, setValue] = useState('')
  const [error, setError] = useState<string | null>(null)
  const type = types.find((t) => t.code === typeCode) ?? types[0]
  const nameOf = (code: string) => types.find((t) => t.code === code)?.name ?? code

  const add = () => {
    if (!type) return
    const problem = checkIdentifier(type.validationRule, value)
    if (problem) return setError(problem)
    const normalised =
      type.validationRule === 'domain' || type.validationRule === 'email'
        ? value.trim().toLowerCase()
        : value.trim()
    if (items.some((i) => i.type === type.code && i.value === normalised))
      return setError('This identifier is already in the list.')
    if (items.length >= limit) return setError(`The allowance is ${limit} identifiers.`)
    onChange([...items, { type: type.code, value: normalised }])
    setValue('')
    setError(null)
  }

  return (
    <fieldset className="space-y-2 rounded-xl border border-border p-3">
      <div className="flex items-center justify-between">
        <legend className="text-xs font-semibold">Identifiers</legend>
        <span className="text-[11px] text-muted-foreground">
          {items.length} added · {Math.max(0, limit - items.length)} remaining
        </span>
      </div>
      <div className="flex flex-col gap-2 sm:flex-row">
        <select
          aria-label="Identifier type"
          className={`${fieldClass} sm:w-48`}
          value={type?.code ?? ''}
          disabled={isLoading}
          onChange={(e) => setTypeCode(e.target.value)}
        >
          {types.map((t) => (
            <option key={t.code} value={t.code}>
              {t.name}
            </option>
          ))}
        </select>
        <input
          aria-label="Identifier value"
          className={fieldClass}
          placeholder={type ? identifierPlaceholder(type.validationRule) : 'Loading types…'}
          value={value}
          maxLength={300}
          onChange={(e) => setValue(e.target.value)}
          onKeyDown={(e) => {
            if (e.key === 'Enter') {
              e.preventDefault()
              add()
            }
          }}
        />
        <RowButton tone="primary" className="h-10 px-4" onClick={add} disabled={!type}>
          <Plus className="size-3.5" aria-hidden="true" /> Add
        </RowButton>
      </div>
      {error && <p className="text-[11px] text-critical">{error}</p>}
      {items.length === 0 ? (
        <Help>
          No identifiers yet. Choose a type, enter a value and click Add. New identifiers start as
          "Pending" until verified.
        </Help>
      ) : (
        <ul className="flex flex-wrap gap-1.5">
          {items.map((i) => (
            <li
              key={`${i.type}:${i.value}`}
              className="inline-flex max-w-full items-center gap-1.5 rounded-full border border-border bg-surface-2 py-1 pl-3 pr-1 text-[12px]"
            >
              <span className="text-muted-foreground">{nameOf(i.type)}:</span>
              <span className="truncate font-medium">{i.value}</span>
              <button
                type="button"
                aria-label={`Remove ${i.value}`}
                className="grid size-5 place-items-center rounded-full hover:bg-critical/15 hover:text-critical"
                onClick={() => onChange(items.filter((x) => x !== i))}
              >
                <X className="size-3" aria-hidden="true" />
              </button>
            </li>
          ))}
        </ul>
      )}
    </fieldset>
  )
}

function OrganizationSelect({
  value,
  onChange,
  disabled,
}: {
  value: string
  onChange: (id: string) => void
  disabled?: boolean
}) {
  const { data, isLoading } = useOrganizations({ pageSize: 100, sort: 'name' })
  return (
    <Field label="Organization">
      <select
        className={fieldClass}
        value={value}
        disabled={disabled || isLoading}
        onChange={(e) => onChange(e.target.value)}
      >
        <option value="">{isLoading ? 'Loading…' : 'Choose an organization'}</option>
        {data?.items.map((o) => (
          <option key={o.id} value={o.id}>
            {o.name}
          </option>
        ))}
      </select>
    </Field>
  )
}

// ── Invitation (temporary password shown once) ───────────────────────────────────────────────────────

/**
 * After an invitation: with e-mail delivery on, confirms the e-mail is queued (no password reaches the browser).
 * Otherwise shows the one-time temporary password, never stored in the browser, for the Super Admin to pass on
 * through a secure channel.
 */
export function InvitationDialog({
  invitation,
  onClose,
}: {
  invitation: Invitation
  onClose: () => void
}) {
  const [copied, setCopied] = useState(false)
  const temporaryPassword = invitation.temporaryPassword
  if (invitation.emailQueued || !temporaryPassword) {
    return (
      <Modal
        title="Invitation e-mail on its way"
        description={`${invitation.email}${invitation.reference ? ` · ${invitation.reference}` : ''}`}
        onClose={onClose}
      >
        <p className="flex gap-2 rounded-lg border border-border bg-surface-2 px-3 py-2 text-sm">
          <Mail className="size-4 shrink-0 text-primary" aria-hidden="true" />
          <span>
            The sign-in details are being e-mailed to <b>{invitation.email}</b>. The temporary
            password is created when the e-mail is sent and is never shown here.
          </span>
        </p>
        <Help>
          The Users list shows the delivery status. If it reads <b>Failed</b> or the user cannot
          find the e-mail (check spam), use <b>Resend invitation</b> – the previous password then
          stops working.
        </Help>
        <div className="flex justify-end">
          <RowButton tone="primary" onClick={onClose}>
            Done
          </RowButton>
        </div>
      </Modal>
    )
  }
  return (
    <Modal
      title="Invitation ready"
      description={`${invitation.email}${invitation.reference ? ` · ${invitation.reference}` : ''}`}
      onClose={onClose}
    >
      <p className="flex gap-2 rounded-lg border border-amber/30 bg-amber/10 px-3 py-2 text-xs text-amber">
        <TriangleAlert className="size-4 shrink-0" aria-hidden="true" />
        This temporary password is shown only once. Give it to the user through a secure channel
        (not in the same e-mail as the address).
      </p>
      <div className="rounded-lg border border-border bg-surface-2 p-3">
        <p className="text-[10px] font-semibold uppercase tracking-wider text-muted-foreground">
          Temporary password
        </p>
        <p className="mt-1 select-all break-all font-mono text-lg">{temporaryPassword}</p>
      </div>
      <Help>
        Valid until {formatDateTime(invitation.expiresAt)}. At first sign-in at <b>/login</b> the
        user chooses their own password and sets up the authenticator app.
      </Help>
      <div className="flex justify-end gap-2">
        <RowButton
          onClick={() =>
            void navigator.clipboard.writeText(temporaryPassword).then(() => setCopied(true))
          }
        >
          {copied ? (
            <Check className="size-3.5" aria-hidden="true" />
          ) : (
            <Copy className="size-3.5" aria-hidden="true" />
          )}
          {copied ? 'Copied' : 'Copy password'}
        </RowButton>
        <RowButton tone="primary" onClick={onClose}>
          Done
        </RowButton>
      </div>
    </Modal>
  )
}

// ── Lost authenticator (reset two-step verification) ────────────────────────────────────────────────

/**
 * Confirms a two-step verification reset (threat T23): explains what happens to the user and asks the acting
 * administrator for a fresh code from their own authenticator app (or their password when they have none – local
 * testing with MFA switched off).
 */
export function ResetMfaDialog({
  user,
  busy,
  error,
  onSubmit,
  onClose,
}: {
  user: { name: string; email: string }
  busy: boolean
  error: string | null
  onSubmit: (proof: { code?: string; password?: string }) => void
  onClose: () => void
}) {
  const [code, setCode] = useState('')
  const [password, setPassword] = useState('')
  const [usePassword, setUsePassword] = useState(false)
  const [problem, setProblem] = useState<string | null>(null)

  const submit = () => {
    if (usePassword) {
      if (!password) return setProblem('Enter your password.')
      setProblem(null)
      return onSubmit({ password })
    }
    const digits = code.replace(/\s/g, '')
    if (!/^\d{6}$/.test(digits))
      return setProblem('Enter the 6-digit code from your authenticator app.')
    setProblem(null)
    onSubmit({ code: digits })
  }

  return (
    <Modal
      title="Reset two-step verification?"
      description={`${user.name} · ${user.email}`}
      onClose={onClose}
      onSubmit={submit}
      submitLabel={busy ? 'Resetting…' : 'Reset authenticator'}
      error={problem ?? error}
    >
      <p className="flex gap-2 rounded-lg border border-amber/30 bg-amber/10 px-3 py-2 text-xs text-amber">
        <TriangleAlert className="size-4 shrink-0" aria-hidden="true" />
        Only do this after confirming the person's identity (for example by phone). Someone who only
        knows their password could otherwise take over the account.
      </p>
      <ul className="list-disc space-y-1 pl-5 text-xs text-muted-foreground">
        <li>
          Their authenticator and recovery codes stop working; they are signed out everywhere.
        </li>
        <li>At the next sign-in they scan a new QR code and get new recovery codes.</li>
        <li>They receive an email about the reset. The action is recorded in the activity log.</li>
      </ul>
      {usePassword ? (
        <Field
          label="Your password"
          hint="Only for accounts without an authenticator (local testing)."
        >
          <input
            type="password"
            className={fieldClass}
            autoComplete="current-password"
            maxLength={1024}
            autoFocus
            value={password}
            onChange={(e) => setPassword(e.target.value)}
          />
        </Field>
      ) : (
        <Field
          label="Your authenticator code"
          hint="Confirm it's you: enter a fresh 6-digit code from your own authenticator app."
        >
          <input
            className={`${fieldClass} font-mono tracking-[0.3em]`}
            inputMode="numeric"
            autoComplete="one-time-code"
            maxLength={7}
            autoFocus
            value={code}
            onChange={(e) => setCode(e.target.value)}
          />
        </Field>
      )}
      <button
        type="button"
        className="text-[11px] font-medium text-primary hover:underline"
        onClick={() => setUsePassword((v) => !v)}
      >
        {usePassword ? 'Use my authenticator code instead' : 'I have no authenticator set up'}
      </button>
    </Modal>
  )
}

// ── Organizations ─────────────────────────────────────────────────────────────────────────────────────

export function CreateOrganizationForm({
  onClose,
  onCreated,
}: {
  onClose: () => void
  onCreated: (result: { id: string; reference: string; firstAdmin?: Invitation }) => void
}) {
  const create = useCreateOrganization()
  const [name, setName] = useState('')
  const [plan, setPlan] = useState<PlanTier>('Starter')
  const [allowances, setAllowances] = useState<Allowances>({ ...PLAN_DEFAULTS.Starter })
  const [identifiers, setIdentifiers] = useState<IdentifierInput[]>([])
  const [modules, setModules] = useState<string[]>([])
  const [period, setPeriod] = useState<Period>(() => ({
    term: 'Trial',
    start: todayIso(),
    end: termEnd(todayIso(), 'Trial'),
    amount: '0',
  }))
  const [adminName, setAdminName] = useState('')
  const [adminEmail, setAdminEmail] = useState('')
  const [error, setError] = useState<string | null>(null)

  const submit = () => {
    const wantsAdmin = adminName.trim() !== '' || adminEmail.trim() !== ''
    const problem =
      (name.trim().length < 2 ? 'Enter the organization name.' : null) ??
      (identifiers.length === 0
        ? 'Add at least one identifier (for example the main domain).'
        : null) ??
      periodProblem(period) ??
      (modules.length === 0 ? 'Select at least one module.' : null) ??
      (wantsAdmin && (adminName.trim().length < 2 || !isEmail(adminEmail.trim()))
        ? 'Enter the first Org Admin’s name and a valid e-mail, or leave both empty.'
        : null)
    if (problem) return setError(problem)

    setError(null)
    create.mutate(
      {
        name: name.trim(),
        plan,
        allowances,
        ...periodBody(period),
        modules,
        identifiers,
        firstAdmin: wantsAdmin
          ? { name: adminName.trim(), email: adminEmail.trim().toLowerCase() }
          : undefined,
      },
      { onSuccess: onCreated, onError: (e) => setError(apiMessage(e)) },
    )
  }

  return (
    <Modal
      title="Add organization"
      description="Creates the tenant, its subscription, identifiers and (optionally) the first Org Admin."
      onClose={onClose}
      onSubmit={submit}
      submitLabel={create.isPending ? 'Creating…' : 'Create organization'}
      error={error}
      wide
    >
      <div className="grid gap-3 sm:grid-cols-[1fr_200px]">
        <Field label="Organization name">
          <input
            className={fieldClass}
            value={name}
            maxLength={150}
            autoFocus
            onChange={(e) => setName(e.target.value)}
            placeholder="Company Pvt Ltd"
          />
        </Field>
        <Field label="Plan">
          <select
            className={fieldClass}
            value={plan}
            onChange={(e) => {
              const next = e.target.value as PlanTier
              setPlan(next)
              setAllowances({ ...PLAN_DEFAULTS[next] })
            }}
          >
            {PLANS.map((p) => (
              <option key={p}>{p}</option>
            ))}
          </select>
        </Field>
      </div>
      <AllowanceFields value={allowances} onChange={setAllowances} />
      <IdentifierEditor
        items={identifiers}
        onChange={setIdentifiers}
        limit={allowances.identifiers}
      />
      <PeriodFields value={period} onChange={setPeriod} />
      <ModuleChecklist value={modules} onChange={setModules} />
      <fieldset className="space-y-2 rounded-xl border border-border p-3">
        <legend className="text-xs font-semibold">First Org Admin (optional)</legend>
        <div className="grid gap-3 sm:grid-cols-2">
          <Field label="Full name">
            <input
              className={fieldClass}
              value={adminName}
              maxLength={100}
              onChange={(e) => setAdminName(e.target.value)}
            />
          </Field>
          <Field label="E-mail address">
            <input
              type="email"
              className={fieldClass}
              value={adminEmail}
              maxLength={254}
              onChange={(e) => setAdminEmail(e.target.value)}
            />
          </Field>
        </div>
        <Help>An invitation with a one-time temporary password is created for this person.</Help>
      </fieldset>
    </Modal>
  )
}

export function EditOrganizationForm({
  org,
  onClose,
}: {
  org: OrganizationDetail
  onClose: () => void
}) {
  const update = useUpdateOrganization()
  const [name, setName] = useState(org.name)
  const [onboarded, setOnboarded] = useState(org.onboardedOn)
  const [modules, setModules] = useState(org.modules)
  const [allowances, setAllowances] = useState<Allowances>(org.allowances)
  const [error, setError] = useState<string | null>(null)

  const submit = () => {
    const problem =
      (name.trim().length < 2 ? 'Enter the organization name.' : null) ??
      (!onboarded || onboarded > todayIso()
        ? 'The onboarded date cannot be in the future.'
        : null) ??
      (modules.length === 0 ? 'Select at least one module.' : null)
    if (problem) return setError(problem)
    update.mutate(
      { id: org.id, name: name.trim(), onboardedOn: onboarded, modules, allowances },
      { onSuccess: onClose, onError: (e) => setError(apiMessage(e)) },
    )
  }

  return (
    <Modal
      title="Edit organization"
      description={org.reference}
      onClose={onClose}
      onSubmit={submit}
      submitLabel={update.isPending ? 'Saving…' : 'Save changes'}
      error={error}
      wide
    >
      <div className="grid gap-3 sm:grid-cols-[1fr_200px]">
        <Field label="Organization name">
          <input
            className={fieldClass}
            value={name}
            maxLength={150}
            autoFocus
            onChange={(e) => setName(e.target.value)}
          />
        </Field>
        <Field label="Onboarded date">
          <input
            type="date"
            className={fieldClass}
            value={onboarded}
            max={todayIso()}
            onChange={(e) => setOnboarded(e.target.value)}
          />
        </Field>
      </div>
      <AllowanceFields value={allowances} onChange={setAllowances} />
      <Help>
        In use: {org.usage.orgAdmins} Org Admins · {org.usage.analysts} Analysts ·{' '}
        {org.usage.identifiers} identifiers. Allowances cannot be lower.
      </Help>
      <ModuleChecklist value={modules} onChange={setModules} />
    </Modal>
  )
}

export function SubscriptionForm({
  org,
  renewal,
  onClose,
}: {
  org: OrganizationDetail
  renewal: boolean
  onClose: () => void
}) {
  const change = useChangeSubscription()
  const renew = useRenewSubscription()
  const [same, setSame] = useState(true)
  const [plan, setPlan] = useState<PlanTier>(org.plan)
  const [modules, setModules] = useState(org.modules)
  const [status, setStatus] = useState<SubscriptionStatus>(org.subscriptionStatus)
  const [period, setPeriod] = useState<Period>(() => {
    if (!renewal)
      return { term: org.term, start: org.startsOn, end: org.endsOn, amount: String(org.amount) }
    const start = org.endsOn > todayIso() ? org.endsOn : todayIso()
    return { term: 'OneYear', start, end: termEnd(start, 'OneYear'), amount: String(org.amount) }
  })
  const [error, setError] = useState<string | null>(null)
  const showPackage = !renewal || !same
  const pending = change.isPending || renew.isPending

  const submit = () => {
    const problem =
      periodProblem(period) ??
      (showPackage && modules.length === 0 ? 'Select at least one module.' : null)
    if (problem) return setError(problem)
    const options = { onSuccess: onClose, onError: (e: unknown) => setError(apiMessage(e)) }
    if (renewal) {
      renew.mutate(
        {
          id: org.id,
          keepPackage: same,
          plan: same ? undefined : plan,
          modules: same ? undefined : modules,
          ...periodBody(period),
        },
        options,
      )
    } else {
      change.mutate({ id: org.id, plan, modules, status, ...periodBody(period) }, options)
    }
  }

  return (
    <Modal
      title={renewal ? 'Renew subscription' : 'Manage subscription'}
      description={`${org.name} · current term ends ${formatDate(org.endsOn)}`}
      onClose={onClose}
      onSubmit={submit}
      submitLabel={pending ? 'Saving…' : renewal ? 'Renew' : 'Save changes'}
      error={error}
      wide
    >
      {renewal && (
        <Field label="Renewal option">
          <select
            className={fieldClass}
            value={same ? 'same' : 'change'}
            onChange={(e) => setSame(e.target.value === 'same')}
          >
            <option value="same">Same plan and modules</option>
            <option value="change">Upgrade / change plan and modules</option>
          </select>
        </Field>
      )}
      {showPackage && (
        <>
          <Field
            label="Plan"
            hint="Allowances (users and identifiers) are changed under Edit organization."
          >
            <select
              className={fieldClass}
              value={plan}
              onChange={(e) => setPlan(e.target.value as PlanTier)}
            >
              {PLANS.map((p) => (
                <option key={p}>{p}</option>
              ))}
            </select>
          </Field>
          <ModuleChecklist value={modules} onChange={setModules} />
        </>
      )}
      <PeriodFields value={period} onChange={setPeriod} />
      {!renewal && (
        <Field label="Subscription status" hint="Scanning runs only in Trial or Active.">
          <select
            className={fieldClass}
            value={status}
            onChange={(e) => setStatus(e.target.value as SubscriptionStatus)}
          >
            {SUBSCRIPTION_STATUSES.map((s) => (
              <option key={s}>{s}</option>
            ))}
          </select>
        </Field>
      )}
      <Help>
        {renewal ? 'A renewal must end after today and after the current end date. ' : ''}Existing
        users and identifiers are kept.
      </Help>
    </Modal>
  )
}

// ── Users ─────────────────────────────────────────────────────────────────────────────────────────────

export function UserForm({
  user,
  organizationId,
  onClose,
  onInvited,
}: {
  user?: AdminUser
  organizationId?: string
  onClose: () => void
  onInvited?: (invitation: Invitation) => void
}) {
  const create = useCreateUser()
  const update = useUpdateUser()
  const [org, setOrg] = useState(user?.organizationId ?? organizationId ?? '')
  const [name, setName] = useState(user?.name ?? '')
  const [email, setEmail] = useState(user?.email ?? '')
  const [role, setRole] = useState<UserRole>(user?.role === 'OrgAdmin' ? 'OrgAdmin' : 'Analyst')
  const [error, setError] = useState<string | null>(null)

  const submit = () => {
    const problem =
      (!org ? 'Choose an organization.' : null) ??
      (name.trim().length < 2 ? 'Enter the full name.' : null) ??
      (!user && !isEmail(email.trim()) ? 'Enter a valid e-mail address.' : null)
    if (problem) return setError(problem)

    const onError = (e: unknown) => setError(apiMessage(e))
    if (user) {
      update.mutate({ id: user.id, name: name.trim(), role }, { onSuccess: onClose, onError })
    } else {
      create.mutate(
        { organizationId: org, name: name.trim(), email: email.trim().toLowerCase(), role },
        {
          onSuccess: (invitation) => {
            onClose()
            onInvited?.(invitation)
          },
          onError,
        },
      )
    }
  }

  return (
    <Modal
      title={user ? 'Edit user' : 'Add user'}
      description={
        user ? user.reference : 'Creates an invitation with a one-time temporary password.'
      }
      onClose={onClose}
      onSubmit={submit}
      submitLabel={
        create.isPending || update.isPending ? 'Saving…' : user ? 'Save changes' : 'Add user'
      }
      error={error}
    >
      {user ? (
        <Field label="Organization">
          <input className={fieldClass} value={user.organizationName ?? ''} readOnly />
        </Field>
      ) : (
        <OrganizationSelect value={org} onChange={setOrg} disabled={!!organizationId} />
      )}
      <Field label="Full name">
        <input
          className={fieldClass}
          value={name}
          maxLength={100}
          autoFocus
          onChange={(e) => setName(e.target.value)}
        />
      </Field>
      <Field
        label="E-mail address"
        hint={
          user
            ? 'The sign-in e-mail cannot be changed here.'
            : 'Used to sign in. Must be unique on the platform.'
        }
      >
        <input
          type="email"
          className={fieldClass}
          value={email}
          maxLength={254}
          readOnly={!!user}
          onChange={(e) => setEmail(e.target.value)}
        />
      </Field>
      <Field label="Role" hint="The organization's seat allowance for the role is checked.">
        <select
          className={fieldClass}
          value={role}
          onChange={(e) => setRole(e.target.value as UserRole)}
        >
          {(['OrgAdmin', 'Analyst'] as const).map((r) => (
            <option key={r} value={r}>
              {ROLE_LABELS[r]}
            </option>
          ))}
        </select>
      </Field>
    </Modal>
  )
}

// ── Identifiers ───────────────────────────────────────────────────────────────────────────────────────

export function IdentifierForm({
  organizationId,
  remaining,
  onClose,
}: {
  organizationId?: string
  remaining?: number
  onClose: () => void
}) {
  const add = useAddIdentifiers()
  const [org, setOrg] = useState(organizationId ?? '')
  const [items, setItems] = useState<IdentifierInput[]>([])
  const [error, setError] = useState<string | null>(null)

  const submit = () => {
    if (!org) return setError('Choose an organization.')
    if (items.length === 0) return setError('Add at least one identifier.')
    add.mutate(
      { organizationId: org, items },
      { onSuccess: onClose, onError: (e) => setError(apiMessage(e)) },
    )
  }

  return (
    <Modal
      title="Add identifiers"
      description="New identifiers start as Pending until they are verified."
      onClose={onClose}
      onSubmit={submit}
      submitLabel={add.isPending ? 'Adding…' : 'Add identifiers'}
      error={error}
      wide
    >
      <OrganizationSelect
        value={org}
        disabled={!!organizationId}
        onChange={(id) => {
          setOrg(id)
          setItems([])
        }}
      />
      <IdentifierEditor items={items} onChange={setItems} limit={remaining ?? 1000} />
      <Help>The API checks the organization's identifier allowance and duplicates.</Help>
    </Modal>
  )
}

/** Approve (optional note, e.g. PoA reference) or reject (reason required). */
export function ReviewIdentifierDialog({
  identifier,
  approve,
  onClose,
}: {
  identifier: Identifier
  approve: boolean
  onClose: () => void
}) {
  const review = useReviewIdentifier()
  const [note, setNote] = useState('')
  const [error, setError] = useState<string | null>(null)

  return (
    <Modal
      title={approve ? 'Verify identifier' : 'Reject identifier'}
      description={`${identifier.typeName} · ${identifier.organizationName}`}
      onClose={onClose}
      onSubmit={() => {
        if (!approve && !note.trim()) return setError('A reason is required when rejecting.')
        review.mutate(
          { id: identifier.id, approve, note: note.trim() || undefined },
          { onSuccess: onClose, onError: (e) => setError(apiMessage(e)) },
        )
      }}
      submitLabel={review.isPending ? 'Saving…' : approve ? 'Verify' : 'Reject'}
      error={error}
    >
      <p className="break-all rounded-lg border border-border bg-surface-2 px-3 py-2 font-mono text-[13px]">
        {identifier.value}
      </p>
      <Field
        label={approve ? 'Note (optional)' : 'Reason'}
        hint={
          approve ? 'For example the Power of Attorney reference.' : 'Shown to the organization.'
        }
      >
        <textarea
          className={`${fieldClass} h-24 py-2`}
          value={note}
          maxLength={500}
          autoFocus
          onChange={(e) => setNote(e.target.value)}
        />
      </Field>
    </Modal>
  )
}

// ── Takedowns ─────────────────────────────────────────────────────────────────────────────────────────

const TAKEDOWN_STATUSES: TakedownStatus[] = ['SubmittedToHost', 'InReview', 'TakenDown', 'Rejected']
const PRIORITIES: TakedownPriority[] = ['Critical', 'High', 'Medium', 'Low']

export function TakedownDialog({ takedown, onClose }: { takedown: Takedown; onClose: () => void }) {
  const update = useUpdateTakedown()
  const [status, setStatus] = useState<TakedownStatus>(takedown.status)
  const [note, setNote] = useState('')
  const [error, setError] = useState<string | null>(null)

  return (
    <Modal
      title={takedown.reference}
      description={`${takedown.organizationName} · ${takedown.vector}`}
      onClose={onClose}
      onSubmit={() => {
        if (status === takedown.status && !note.trim()) return onClose()
        update.mutate(
          { id: takedown.id, status, note: note.trim() || undefined },
          { onSuccess: onClose, onError: (e) => setError(apiMessage(e)) },
        )
      }}
      submitLabel={update.isPending ? 'Saving…' : 'Update'}
      error={error}
    >
      <dl className="grid grid-cols-[120px_1fr] gap-x-3 gap-y-2.5 text-[13px]">
        <dt className="text-muted-foreground">Reported target</dt>
        <dd className="min-w-0">
          <p className="font-semibold">{takedown.title}</p>
          <p className="break-all font-mono text-[12px] text-muted-foreground">
            {takedown.targetUrl}
          </p>
        </dd>
        <dt className="text-muted-foreground">Priority</dt>
        <dd>
          <StatusBadge status={takedown.priority} />
        </dd>
        <dt className="text-muted-foreground">Filed / due</dt>
        <dd>
          {formatDate(takedown.filedOn)} → {formatDate(takedown.dueOn)}
        </dd>
        {takedown.latestNote && (
          <>
            <dt className="text-muted-foreground">Latest note</dt>
            <dd>{takedown.latestNote}</dd>
          </>
        )}
      </dl>
      <Field label="Status">
        <select
          className={fieldClass}
          value={status}
          onChange={(e) => setStatus(e.target.value as TakedownStatus)}
        >
          {TAKEDOWN_STATUSES.map((s) => (
            <option key={s} value={s}>
              {TAKEDOWN_STATUS_LABELS[s]}
            </option>
          ))}
        </select>
      </Field>
      <Field label="Note (optional)">
        <textarea
          className={`${fieldClass} h-20 py-2`}
          value={note}
          maxLength={1000}
          onChange={(e) => setNote(e.target.value)}
        />
      </Field>
      <Help>The target is shown as text only – it is never opened from the CPanel.</Help>
    </Modal>
  )
}

export function FileTakedownForm({ onClose }: { onClose: () => void }) {
  const file = useFileTakedown()
  const [org, setOrg] = useState('')
  const [title, setTitle] = useState('')
  const [vector, setVector] = useState('')
  const [targetUrl, setTargetUrl] = useState('')
  const [priority, setPriority] = useState<TakedownPriority>('High')
  const [dueOn, setDueOn] = useState(() => {
    const d = new Date(`${todayIso()}T00:00:00Z`)
    d.setUTCDate(d.getUTCDate() + 7)
    return d.toISOString().slice(0, 10)
  })
  const [error, setError] = useState<string | null>(null)

  const submit = () => {
    let validUrl = false
    try {
      validUrl = ['http:', 'https:'].includes(new URL(targetUrl.trim()).protocol)
    } catch {
      validUrl = false
    }
    const problem =
      (!org ? 'Choose an organization.' : null) ??
      (!title.trim() || !vector.trim() ? 'Enter what was found and how.' : null) ??
      (!validUrl ? 'Enter the full http(s) link of the target.' : null) ??
      (dueOn < todayIso() ? 'The due date cannot be in the past.' : null)
    if (problem) return setError(problem)
    file.mutate(
      {
        organizationId: org,
        title: title.trim(),
        vector: vector.trim(),
        targetUrl: targetUrl.trim(),
        priority,
        dueOn,
      },
      { onSuccess: onClose, onError: (e) => setError(apiMessage(e)) },
    )
  }

  return (
    <Modal
      title="File takedown"
      description="On behalf of an organization (e.g. under its Power of Attorney)."
      onClose={onClose}
      onSubmit={submit}
      submitLabel={file.isPending ? 'Filing…' : 'File takedown'}
      error={error}
    >
      <OrganizationSelect value={org} onChange={setOrg} />
      <Field label="What was found">
        <input
          className={fieldClass}
          value={title}
          maxLength={150}
          placeholder="Rogue mobile app"
          onChange={(e) => setTitle(e.target.value)}
        />
      </Field>
      <Field label="Detection / abuse type">
        <input
          className={fieldClass}
          value={vector}
          maxLength={100}
          placeholder="Rogue app detection"
          onChange={(e) => setVector(e.target.value)}
        />
      </Field>
      <Field label="Target link">
        <input
          className={fieldClass}
          value={targetUrl}
          maxLength={2000}
          placeholder="https://…"
          onChange={(e) => setTargetUrl(e.target.value)}
        />
      </Field>
      <div className="grid gap-3 sm:grid-cols-2">
        <Field label="Priority">
          <select
            className={fieldClass}
            value={priority}
            onChange={(e) => setPriority(e.target.value as TakedownPriority)}
          >
            {PRIORITIES.map((p) => (
              <option key={p}>{p}</option>
            ))}
          </select>
        </Field>
        <Field label="Due date">
          <input
            type="date"
            className={fieldClass}
            value={dueOn}
            min={todayIso()}
            onChange={(e) => setDueOn(e.target.value)}
          />
        </Field>
      </div>
    </Modal>
  )
}
