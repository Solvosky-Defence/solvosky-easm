import { ArrowDown, ArrowUp } from 'lucide-react'
import { useState } from 'react'
import { ErrorState, LoadingState } from '../../components/feedback/States'
import { cn } from '../../lib/cn'
import { apiMessage } from './format'
import { SaveBar, Section } from './settings'
import {
  useIdentifierTypeSettings,
  usePlanSettings,
  useSaveIdentifierTypes,
  useSavePlan,
} from './settings-api'
import type {
  IdentifierTypeSettings,
  IdentifierTypeSettingsResponse,
  PlanSettings,
} from './settings-api'
import { limitError, moveItem, PLAN_LIMITS } from './settings-form'
import { ConfirmModal, fieldClass, IconButton, PlanPill } from './ui'
import { useModuleOptions } from './use-module-options'

// The Plans and Identifier types tabs of CPanel → Platform settings.

// ── Plans ─────────────────────────────────────────────────────────────────────────────────────────────

export function PlanSettingsTab() {
  const { data, error, refetch } = usePlanSettings()
  if (error && !data) return <ErrorState error={error} onRetry={() => void refetch()} />
  if (!data) return <LoadingState label="Loading plans…" />
  return (
    <>
      <p className="mb-4 max-w-3xl text-[13px] leading-relaxed text-muted-foreground">
        What the “Add organization” form starts with for each plan. You can still change every value
        there. Existing organizations keep their own allowances and modules.
      </p>
      <div className="grid gap-4 xl:grid-cols-3">
        {data.plans.map((plan) => (
          <PlanCard key={plan.plan} saved={plan} />
        ))}
      </div>
    </>
  )
}

const planDraft = (p: PlanSettings) => ({
  orgAdmins: String(p.orgAdmins),
  analysts: String(p.analysts),
  identifiers: String(p.identifiers),
  modules: p.modules,
})

const PLAN_FIELDS = [
  { key: 'orgAdmins', label: 'Org Admins' },
  { key: 'analysts', label: 'Analysts' },
  { key: 'identifiers', label: 'Identifiers' },
] as const

function PlanCard({ saved }: { saved: PlanSettings }) {
  const save = useSavePlan()
  const { options, isLoading } = useModuleOptions()
  const [draft, setDraft] = useState(() => planDraft(saved))
  const key = (d: typeof draft) => JSON.stringify({ ...d, modules: [...d.modules].sort() })
  const changed = key(draft) !== key(planDraft(saved))
  const invalid = PLAN_FIELDS.some((f) => limitError(draft[f.key], PLAN_LIMITS[f.key]) !== null)

  const submit = () =>
    save.mutate(
      {
        plan: saved.plan,
        orgAdmins: Number(draft.orgAdmins),
        analysts: Number(draft.analysts),
        identifiers: Number(draft.identifiers),
        modules: draft.modules,
      },
      {
        onSuccess: (result) => {
          const next = result.plans.find((p) => p.plan === saved.plan)
          if (next) setDraft(planDraft(next))
        },
      },
    )

  return (
    <section aria-label={`${saved.plan} plan`} className="panel flex flex-col p-5">
      <div>
        <PlanPill plan={saved.plan} />
      </div>
      <div className="mt-4 space-y-3">
        {PLAN_FIELDS.map((field) => {
          const error = limitError(draft[field.key], PLAN_LIMITS[field.key])
          return (
            <label key={field.key} className="block">
              <span className="flex items-center justify-between gap-3">
                <span className="text-[13px] font-semibold">{field.label}</span>
                <input
                  type="number"
                  inputMode="numeric"
                  step={1}
                  min={PLAN_LIMITS[field.key].min}
                  max={PLAN_LIMITS[field.key].max}
                  className={cn(
                    fieldClass,
                    'w-28 text-right tabular-nums',
                    error && 'border-critical',
                  )}
                  value={draft[field.key]}
                  aria-invalid={!!error}
                  onChange={(e) => setDraft((d) => ({ ...d, [field.key]: e.target.value }))}
                />
              </span>
              {error && <span className="mt-1 block text-xs text-critical">{error}</span>}
            </label>
          )
        })}
      </div>
      <fieldset className="mt-5 mb-5 flex-1">
        <legend className="mb-2 text-[13px] font-semibold">Modules selected by default</legend>
        {isLoading && <p className="text-xs text-muted-foreground">Loading modules…</p>}
        <div className="space-y-1.5">
          {options.map((option) => (
            <label key={option.code} className="flex items-center gap-2 text-[13px]">
              <input
                type="checkbox"
                className="accent-primary"
                checked={draft.modules.includes(option.code)}
                onChange={(e) =>
                  setDraft((d) => ({
                    ...d,
                    modules: e.target.checked
                      ? [...d.modules, option.code]
                      : d.modules.filter((c) => c !== option.code),
                  }))
                }
              />
              <span className="min-w-0 truncate">{option.name}</span>
              {option.status === 'ComingSoon' && (
                <span className="ml-auto text-[11px] text-muted-foreground">Coming soon</span>
              )}
            </label>
          ))}
        </div>
      </fieldset>
      <SaveBar
        changed={changed}
        invalid={invalid}
        saving={save.isPending}
        saved={save.isSuccess}
        error={save.error ? apiMessage(save.error) : null}
        hint=""
        onSave={submit}
        onReset={() => setDraft(planDraft(saved))}
      />
    </section>
  )
}

// ── Identifier types ──────────────────────────────────────────────────────────────────────────────────

export function IdentifierTypesTab() {
  const { data, error, refetch } = useIdentifierTypeSettings()
  if (error && !data) return <ErrorState error={error} onRetry={() => void refetch()} />
  if (!data) return <LoadingState label="Loading identifier types…" />
  return <IdentifierTypesForm data={data} />
}

/** What a type accepts, in plain words (the rule itself is fixed). */
function ruleLabel(rule: string): string {
  const [name, host] = rule.split(':', 2)
  switch (name) {
    case 'domain':
      return 'A domain name, such as example.com'
    case 'public-ip':
      return 'A public IPv4 or IPv6 address'
    case 'https-url':
      return host ? `A link on ${host}` : 'Any https:// link'
    case 'email':
      return 'An e-mail address'
    case 'keyword':
      return '2 to 100 characters'
    case 'bin':
      return '6 or 8 digits'
    default:
      return rule
  }
}

const typesKey = (types: IdentifierTypeSettings[]) =>
  JSON.stringify(types.map((t) => [t.code, t.name.trim(), t.isActive]))

function IdentifierTypesForm({ data }: { data: IdentifierTypeSettingsResponse }) {
  const save = useSaveIdentifierTypes()
  const [types, setTypes] = useState(data.types)
  const [confirm, setConfirm] = useState(false)
  const changed = typesKey(types) !== typesKey(data.types)
  const nameMissing = types.some((t) => !t.name.trim())
  const noneActive = types.every((t) => !t.isActive)
  const switchedOff = types.filter(
    (t) => !t.isActive && data.types.find((s) => s.code === t.code)?.isActive,
  )

  const set = (code: string, changes: Partial<IdentifierTypeSettings>) =>
    setTypes((list) => list.map((t) => (t.code === code ? { ...t, ...changes } : t)))

  const submit = () =>
    save.mutate(
      types.map((t) => ({ code: t.code, name: t.name.trim(), isActive: t.isActive })),
      { onSuccess: (result) => setTypes(result.types) },
    )

  return (
    <>
      <Section
        title="Identifier types"
        description="The types offered when identifiers are added. Switching one off stops new ones; existing identifiers stay and are still scanned."
      >
        {types.map((type, index) => (
          <div
            key={type.code}
            className="grid items-center gap-x-4 gap-y-2 px-5 py-3 lg:grid-cols-[minmax(0,1fr)_minmax(0,1fr)_88px_72px]"
          >
            <input
              className={fieldClass}
              aria-label={`Name of ${type.name || type.code}`}
              value={type.name}
              maxLength={100}
              onChange={(e) => set(type.code, { name: e.target.value })}
            />
            <div className="min-w-0 text-xs text-muted-foreground">
              <p className="truncate">{ruleLabel(type.validationRule)}</p>
              <p className="mt-0.5 tabular-nums">
                {type.inUse === 0 ? 'Not used yet' : `${type.inUse.toLocaleString('en-IN')} in use`}
              </p>
            </div>
            <label className="flex items-center gap-2 text-[13px]">
              <input
                type="checkbox"
                className="accent-primary"
                checked={type.isActive}
                aria-label={`Allow new ${type.name || type.code}`}
                onChange={(e) => set(type.code, { isActive: e.target.checked })}
              />
              {type.isActive ? 'On' : 'Off'}
            </label>
            <span className="flex gap-1.5">
              <IconButton
                aria-label={`Move ${type.name} up`}
                disabled={index === 0}
                onClick={() => setTypes((list) => moveItem(list, index, -1))}
              >
                <ArrowUp className="size-4" aria-hidden="true" />
              </IconButton>
              <IconButton
                aria-label={`Move ${type.name} down`}
                disabled={index === types.length - 1}
                onClick={() => setTypes((list) => moveItem(list, index, 1))}
              >
                <ArrowDown className="size-4" aria-hidden="true" />
              </IconButton>
            </span>
          </div>
        ))}
      </Section>
      {(nameMissing || noneActive) && (
        <p role="alert" className="mb-3 text-xs text-critical">
          {nameMissing
            ? 'Every identifier type needs a name.'
            : 'At least one identifier type must stay on.'}
        </p>
      )}
      <SaveBar
        changed={changed}
        invalid={nameMissing || noneActive}
        saving={save.isPending}
        saved={save.isSuccess}
        error={save.error ? apiMessage(save.error) : null}
        lastChange={data.lastChange}
        onSave={() => (switchedOff.length > 0 ? setConfirm(true) : submit())}
        onReset={() => setTypes(data.types)}
      />
      {confirm && (
        <ConfirmModal
          title="Switch off identifier types?"
          message={`New identifiers of these types can no longer be added: ${switchedOff.map((t) => t.name.trim()).join(', ')}. Existing ones stay and are still scanned.`}
          confirmLabel="Save changes"
          onConfirm={submit}
          onClose={() => setConfirm(false)}
        />
      )}
    </>
  )
}
