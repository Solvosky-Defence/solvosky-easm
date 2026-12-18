import { ArrowDown, ArrowUp, ChevronDown } from 'lucide-react'
import { useId, useState } from 'react'
import type { ReactNode } from 'react'
import { Link } from 'react-router'
import { moduleIcon } from '../../../config/module-icons'
import { cn } from '../../../lib/cn'
import type { CatalogStatus } from '../../catalog/api'
import { fieldClass, IconButton, RowButton } from '../ui'
import {
  allowedStatuses,
  GENERAL_LIMITS,
  limitError,
  moduleChanged,
  moveItem,
  SCANNING_LIMITS,
  STATUS_LABELS,
} from './form-rules'
import type { Limit } from './form-rules'
import { exampleGeneral, exampleModules, exampleScanning } from './example-data'
import type { GeneralSettings, ModuleSettings, ScanningSettings } from './example-data'

// TEMPLATE of CPanel → Platform settings: General, Modules and Scanning. Layout and field checks only: it reads
// example data, calls no API and saves nothing. docs/platform-settings.md describes what each control has to do.

// ── Shared pieces ─────────────────────────────────────────────────────────────────────────────────────

export function Section({
  title,
  description,
  children,
}: {
  title: string
  description?: ReactNode
  children: ReactNode
}) {
  return (
    <section className="panel mb-4 overflow-hidden">
      <div className="border-b border-border px-5 py-4">
        <h2 className="text-sm font-bold">{title}</h2>
        {description && <p className="mt-0.5 text-xs text-muted-foreground">{description}</p>}
      </div>
      <div className="divide-y divide-border">{children}</div>
    </section>
  )
}

/** One setting: name and explanation on the left, its control on the right. */
function SettingRow({
  label,
  help,
  htmlFor,
  serverDefault,
  error,
  children,
}: {
  label: string
  help: ReactNode
  htmlFor: string
  serverDefault?: boolean
  error?: string | null
  children: ReactNode
}) {
  return (
    <div className="flex flex-wrap items-center justify-between gap-x-8 gap-y-2 px-5 py-4">
      <div className="min-w-0 flex-1 basis-72">
        <div className="flex flex-wrap items-center gap-2">
          <label htmlFor={htmlFor} className="text-[13px] font-semibold">
            {label}
          </label>
          {serverDefault && (
            <span
              className="rounded-full border border-border bg-surface-2 px-2 py-0.5 text-[10.5px] text-muted-foreground"
              title="Not changed here yet. The value comes from the server's configuration."
            >
              Server default
            </span>
          )}
        </div>
        <p className="mt-0.5 max-w-2xl text-xs leading-relaxed text-muted-foreground">{help}</p>
        {error && (
          <p id={`${htmlFor}-error`} role="alert" className="mt-1 text-xs text-critical">
            {error}
          </p>
        )}
      </div>
      <div className="shrink-0">{children}</div>
    </div>
  )
}

function NumberRow({
  label,
  help,
  unit,
  limit,
  value,
  onChange,
  serverDefault,
}: {
  label: string
  help: ReactNode
  unit: string
  limit: Limit
  value: string
  onChange: (value: string) => void
  serverDefault?: boolean
}) {
  const id = useId()
  const error = limitError(value, limit)
  return (
    <SettingRow label={label} help={help} htmlFor={id} error={error} serverDefault={serverDefault}>
      <span className="flex items-center gap-2">
        <input
          id={id}
          type="number"
          inputMode="numeric"
          min={limit.min}
          max={limit.max}
          step={1}
          className={cn(fieldClass, 'w-24 text-right tabular-nums', error && 'border-critical')}
          value={value}
          aria-invalid={!!error}
          aria-describedby={error ? `${id}-error` : undefined}
          onChange={(e) => onChange(e.target.value)}
        />
        <span className="w-24 text-xs text-muted-foreground">{unit}</span>
      </span>
    </SettingRow>
  )
}

function SwitchRow({
  label,
  help,
  checked,
  onChange,
  serverDefault,
}: {
  label: string
  help: ReactNode
  checked: boolean
  onChange: (checked: boolean) => void
  serverDefault?: boolean
}) {
  const id = useId()
  return (
    <SettingRow label={label} help={help} htmlFor={id} serverDefault={serverDefault}>
      <span className="flex items-center gap-2.5">
        <span className="w-6 text-right text-xs font-medium text-muted-foreground">
          {checked ? 'On' : 'Off'}
        </span>
        <button
          id={id}
          type="button"
          role="switch"
          aria-checked={checked}
          onClick={() => onChange(!checked)}
          className={cn(
            'relative h-6 w-11 rounded-full border transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/40',
            checked ? 'border-primary bg-primary' : 'border-input bg-muted',
          )}
        >
          <span
            aria-hidden="true"
            className={cn(
              'absolute top-0.5 left-0.5 size-[18px] rounded-full bg-white shadow-sm transition-transform',
              checked && 'translate-x-5',
            )}
          />
        </button>
      </span>
    </SettingRow>
  )
}

/** Save stays off in the template; "Discard changes" puts the example values back. */
export function SaveBar({
  changed,
  hint,
  onReset,
}: {
  changed: boolean
  hint?: string
  onReset: () => void
}) {
  return (
    <div className="flex flex-wrap items-center justify-between gap-3">
      <p className="text-xs text-muted-foreground">{hint}</p>
      <div className="flex items-center gap-2">
        {changed && (
          <RowButton className="h-9 px-4 text-[13px]" onClick={onReset}>
            Discard changes
          </RowButton>
        )}
        <RowButton tone="primary" className="h-9 px-5 text-[13px]" disabled>
          Save changes
        </RowButton>
      </div>
    </div>
  )
}

// ── General ───────────────────────────────────────────────────────────────────────────────────────────

const generalDraft = (d: GeneralSettings) => ({
  trialDays: String(d.trialDays),
  invitationExpiryHours: String(d.invitationExpiryHours),
  timeZone: d.timeZone,
})

export function GeneralSettingsTab() {
  const data = exampleGeneral
  const [draft, setDraft] = useState(() => generalDraft(data))
  const zoneId = useId()
  const set = (changes: Partial<typeof draft>) => setDraft((d) => ({ ...d, ...changes }))
  const changed = JSON.stringify(draft) !== JSON.stringify(generalDraft(data))
  return (
    <>
      <Section title="Subscriptions and invitations">
        <NumberRow
          label="Free trial length"
          help="Used for new trials. Trials that are already running keep their end date."
          unit="days"
          limit={GENERAL_LIMITS.trialDays}
          value={draft.trialDays}
          onChange={(trialDays) => set({ trialDays })}
        />
        <NumberRow
          label="Invitation expiry"
          help="How long the temporary password in a new invitation works."
          unit="hours"
          limit={GENERAL_LIMITS.invitationExpiryHours}
          value={draft.invitationExpiryHours}
          onChange={(invitationExpiryHours) => set({ invitationExpiryHours })}
        />
      </Section>
      <Section title="Date and time">
        <SettingRow
          label="Display time zone"
          help="Times in the CPanel and in every workspace are shown in this zone. Subscription dates, daily limits and e-mails stay in India time."
          htmlFor={zoneId}
        >
          <select
            id={zoneId}
            className={cn(fieldClass, 'w-56')}
            value={draft.timeZone}
            onChange={(e) => set({ timeZone: e.target.value })}
          >
            {(data.timeZones.includes(draft.timeZone)
              ? data.timeZones
              : [draft.timeZone, ...data.timeZones]
            ).map((zone) => (
              <option key={zone} value={zone}>
                {zone.replaceAll('_', ' ')}
              </option>
            ))}
          </select>
        </SettingRow>
      </Section>
      <SaveBar changed={changed} onReset={() => setDraft(generalDraft(data))} />
    </>
  )
}

// ── Scanning ──────────────────────────────────────────────────────────────────────────────────────────

/** The working kill switch is on the Scans page. */
function KillSwitchPanel() {
  return (
    <section className="panel mb-4 flex flex-wrap items-center justify-between gap-4 px-5 py-4">
      <div className="min-w-0 flex-1 basis-72">
        <h2 className="text-sm font-bold">All scanning</h2>
        <p className="mt-0.5 text-xs text-muted-foreground">
          Emergency stop for every organization. Until this page is connected, use the button on the
          Scans page.
        </p>
      </div>
      <Link
        to="/admin/scans"
        className="text-[13px] font-semibold text-primary underline-offset-4 hover:underline"
      >
        Open Scans
      </Link>
    </section>
  )
}

const scanningDraft = (d: ScanningSettings) => ({
  dailyManualLimit: String(d.dailyManualLimit),
  autoScans: d.autoScans,
  autoIntervalHours: String(d.autoIntervalHours),
  parallelScans: String(d.parallelScans),
  dnsPerSecond: String(d.dnsPerSecond),
  httpPerSecond: String(d.httpPerSecond),
  portScan: d.portScan,
  wafProbe: d.wafProbe,
  ipLocation: d.ipLocation,
})

export function ScanningSettingsTab() {
  const data = exampleScanning
  const [draft, setDraft] = useState(() => scanningDraft(data))
  const set = (changes: Partial<typeof draft>) => setDraft((d) => ({ ...d, ...changes }))
  const changed = JSON.stringify(draft) !== JSON.stringify(scanningDraft(data))
  const isDefault = (key: keyof ScanningSettings) => key !== 'dailyManualLimit'

  return (
    <>
      <KillSwitchPanel />
      <Section
        title="When scans run"
        description="Changes apply from the next scan on, without a restart."
      >
        <NumberRow
          label="Manual scans per day"
          help="“Scan now” runs allowed for each module of an organization per day."
          unit="per module"
          limit={SCANNING_LIMITS.dailyManualLimit}
          value={draft.dailyManualLimit}
          onChange={(dailyManualLimit) => set({ dailyManualLimit })}
        />
        <SwitchRow
          label="Automatic scans"
          help="Runs modules set to Auto on a schedule, and first scans that could not run earlier. Off: only requested scans run."
          checked={draft.autoScans}
          onChange={(autoScans) => set({ autoScans })}
          serverDefault={isDefault('autoScans')}
        />
        <NumberRow
          label="Time between automatic scans"
          help="Applies to each module set to Auto. 24 hours is once a day."
          unit="hours"
          limit={SCANNING_LIMITS.autoIntervalHours}
          value={draft.autoIntervalHours}
          onChange={(autoIntervalHours) => set({ autoIntervalHours })}
          serverDefault={isDefault('autoIntervalHours')}
        />
      </Section>
      <Section title="What scans check">
        <SwitchRow
          label="Port scan"
          help="Surface Intelligence Port Exposure connects to a fixed list of ports on customers’ own servers. Off: earlier results stay."
          checked={draft.portScan}
          onChange={(portScan) => set({ portScan })}
          serverDefault={isDefault('portScan')}
        />
        <SwitchRow
          label="WAF test request"
          help="WAF Status sends one harmless test request per site to see whether a firewall blocks it. Off: it reads headers, cookies and DNS only."
          checked={draft.wafProbe}
          onChange={(wafProbe) => set({ wafProbe })}
          serverDefault={isDefault('wafProbe')}
        />
        <SwitchRow
          label="IP location lookups"
          help="Finds the network owner, city and country of IP addresses for IP Tracking, WHOIS and the threat map."
          checked={draft.ipLocation}
          onChange={(ipLocation) => set({ ipLocation })}
          serverDefault={isDefault('ipLocation')}
        />
      </Section>
      <Section
        title="Speed"
        description="Higher values finish sooner but use more memory and put more load on customers’ servers."
      >
        <NumberRow
          label="Scans at the same time"
          help="Each extra scan needs more memory. Keep this at 1 on a small server (512 MB)."
          unit="scans"
          limit={SCANNING_LIMITS.parallelScans}
          value={draft.parallelScans}
          onChange={(parallelScans) => set({ parallelScans })}
          serverDefault={isDefault('parallelScans')}
        />
        <NumberRow
          label="DNS lookups"
          help="Highest rate for one scan."
          unit="per second"
          limit={SCANNING_LIMITS.dnsPerSecond}
          value={draft.dnsPerSecond}
          onChange={(dnsPerSecond) => set({ dnsPerSecond })}
          serverDefault={isDefault('dnsPerSecond')}
        />
        <NumberRow
          label="Web requests"
          help="Highest rate for one scan."
          unit="per second"
          limit={SCANNING_LIMITS.httpPerSecond}
          value={draft.httpPerSecond}
          onChange={(httpPerSecond) => set({ httpPerSecond })}
          serverDefault={isDefault('httpPerSecond')}
        />
      </Section>
      <SaveBar changed={changed} onReset={() => setDraft(scanningDraft(data))} />
    </>
  )
}

// ── Modules ───────────────────────────────────────────────────────────────────────────────────────────

export function ModuleSettingsTab() {
  const [modules, setModules] = useState(exampleModules)
  const [openCode, setOpenCode] = useState<string | null>(null)

  return (
    <>
      <p className="mb-4 max-w-3xl text-[13px] leading-relaxed text-muted-foreground">
        Names, status and order of the modules in every workspace. A hidden module disappears from
        the menu, but its data is kept and its scans continue.
      </p>
      <ul className="panel mb-4 divide-y divide-border overflow-hidden">
        {modules.map((module, index) => (
          <li key={module.code}>
            <ModuleRow
              module={module}
              open={openCode === module.code}
              onToggle={() => setOpenCode((c) => (c === module.code ? null : module.code))}
              onMoveUp={index > 0 ? () => setModules((m) => moveItem(m, index, -1)) : undefined}
              onMoveDown={
                index < modules.length - 1
                  ? () => setModules((m) => moveItem(m, index, 1))
                  : undefined
              }
            />
          </li>
        ))}
      </ul>
    </>
  )
}

const STATUS_PILLS: Record<CatalogStatus, string> = {
  Active: 'border-emerald/30 bg-emerald/12 text-emerald',
  Beta: 'border-info/30 bg-info/12 text-info',
  ComingSoon: 'border-amber/30 bg-amber/12 text-amber',
  Hidden: 'border-border bg-muted text-muted-foreground',
}

function ModuleRow({
  module,
  open,
  onToggle,
  onMoveUp,
  onMoveDown,
}: {
  module: ModuleSettings
  open: boolean
  onToggle: () => void
  onMoveUp?: () => void
  onMoveDown?: () => void
}) {
  const Icon = moduleIcon(module.iconKey)
  const pages = module.subModules.length
  return (
    <>
      <div className="flex items-center gap-3 px-5 py-3">
        <button
          type="button"
          aria-expanded={open}
          onClick={onToggle}
          className="flex min-w-0 flex-1 items-center gap-3 rounded-lg text-left focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/40"
        >
          <ChevronDown
            className={cn(
              'size-4 shrink-0 text-muted-foreground transition-transform',
              !open && '-rotate-90',
            )}
            aria-hidden="true"
          />
          <Icon className="size-4.5 shrink-0 text-primary" aria-hidden="true" />
          <span className="min-w-0">
            <span className="block truncate text-[13.5px] font-semibold">{module.name}</span>
            <span className="block truncate text-[11px] text-muted-foreground">
              {pages === 0 ? 'No pages' : `${pages} ${pages === 1 ? 'page' : 'pages'}`}
              {!module.hasScanner && ' · no scanner yet'}
            </span>
          </span>
        </button>
        <span
          className={cn(
            'rounded-full border px-2.5 py-0.5 text-[11.5px] font-medium',
            STATUS_PILLS[module.status],
          )}
        >
          {STATUS_LABELS[module.status]}
        </span>
        <IconButton aria-label={`Move ${module.name} up`} disabled={!onMoveUp} onClick={onMoveUp}>
          <ArrowUp className="size-4" aria-hidden="true" />
        </IconButton>
        <IconButton
          aria-label={`Move ${module.name} down`}
          disabled={!onMoveDown}
          onClick={onMoveDown}
        >
          <ArrowDown className="size-4" aria-hidden="true" />
        </IconButton>
      </div>
      {open && <ModuleForm module={module} />}
    </>
  )
}

function ModuleForm({ module }: { module: ModuleSettings }) {
  const [draft, setDraft] = useState(module)
  const changed = moduleChanged(module, draft)
  const names = [draft.name, ...draft.subModules.map((s) => s.name)]
  const invalid = names.some((n) => !n.trim())

  const setPage = (code: string, changes: { name?: string; status?: CatalogStatus }) =>
    setDraft((d) => ({
      ...d,
      subModules: d.subModules.map((s) => (s.code === code ? { ...s, ...changes } : s)),
    }))

  return (
    <div className="border-t border-border bg-surface-2/50 px-5 py-4">
      <div className="grid items-center gap-x-3 gap-y-2 lg:grid-cols-[minmax(0,1fr)_170px_72px]">
        <NameAndStatus
          label="Module"
          name={draft.name}
          status={draft.status}
          statuses={allowedStatuses(module.hasScanner, module.status)}
          onName={(name) => setDraft((d) => ({ ...d, name }))}
          onStatus={(status) => setDraft((d) => ({ ...d, status }))}
        />
        <span className="hidden lg:block" />
        {draft.subModules.length > 0 && (
          <p className="mt-2 text-xs font-semibold text-muted-foreground lg:col-span-3">Pages</p>
        )}
        {draft.subModules.map((page, index) => (
          <PageFields
            key={page.code}
            name={page.name}
            status={page.status}
            statuses={allowedStatuses(
              page.hasScanner,
              module.subModules.find((s) => s.code === page.code)?.status ?? page.status,
            )}
            onName={(name) => setPage(page.code, { name })}
            onStatus={(status) => setPage(page.code, { status })}
            onMove={(by) =>
              setDraft((d) => ({ ...d, subModules: moveItem(d.subModules, index, by) }))
            }
            first={index === 0}
            last={index === draft.subModules.length - 1}
          />
        ))}
      </div>
      {invalid && (
        <p role="alert" className="mt-3 text-xs text-critical">
          Every module and page needs a name.
        </p>
      )}
      <div className="mt-4">
        <SaveBar
          changed={changed}
          hint={
            module.hasScanner
              ? undefined
              : 'Active and Beta become available once it has a scanner.'
          }
          onReset={() => setDraft(module)}
        />
      </div>
    </div>
  )
}

function NameAndStatus({
  label,
  name,
  status,
  statuses,
  onName,
  onStatus,
}: {
  label: string
  name: string
  status: CatalogStatus
  statuses: CatalogStatus[]
  onName: (name: string) => void
  onStatus: (status: CatalogStatus) => void
}) {
  return (
    <>
      <input
        className={fieldClass}
        aria-label={`${label} name`}
        value={name}
        maxLength={100}
        onChange={(e) => onName(e.target.value)}
      />
      <select
        className={fieldClass}
        aria-label={`Status of ${name || label}`}
        value={status}
        onChange={(e) => onStatus(e.target.value as CatalogStatus)}
      >
        {statuses.map((s) => (
          <option key={s} value={s}>
            {STATUS_LABELS[s]}
          </option>
        ))}
      </select>
    </>
  )
}

function PageFields({
  onMove,
  first,
  last,
  ...fields
}: {
  name: string
  status: CatalogStatus
  statuses: CatalogStatus[]
  onName: (name: string) => void
  onStatus: (status: CatalogStatus) => void
  onMove: (by: -1 | 1) => void
  first: boolean
  last: boolean
}) {
  return (
    <>
      <NameAndStatus label="Page" {...fields} />
      <span className="flex gap-1.5">
        <IconButton
          aria-label={`Move ${fields.name} up`}
          disabled={first}
          onClick={() => onMove(-1)}
        >
          <ArrowUp className="size-4" aria-hidden="true" />
        </IconButton>
        <IconButton
          aria-label={`Move ${fields.name} down`}
          disabled={last}
          onClick={() => onMove(1)}
        >
          <ArrowDown className="size-4" aria-hidden="true" />
        </IconButton>
      </span>
    </>
  )
}
