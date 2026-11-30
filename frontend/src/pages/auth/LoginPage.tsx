import {
  ArrowRight,
  Check,
  Copy,
  Download,
  Eye,
  EyeOff,
  Info,
  KeyRound,
  LoaderCircle,
  LockKeyhole,
  ShieldCheck,
  UserRound,
} from 'lucide-react'
import { QRCodeSVG } from 'qrcode.react'
import { useCallback, useEffect, useRef, useState } from 'react'
import type { FormEvent, InputHTMLAttributes, ReactNode } from 'react'
import { Navigate, useLocation, useNavigate } from 'react-router'
import { Button } from '../../components/ui/Button'
import {
  beginMfaEnrolment,
  confirmMfaEnrolment,
  setInitialPassword,
  signInWithPassword,
  verifyMfa,
} from '../../features/auth/api'
import type {
  LoginSurface,
  MfaEnrolment,
  SessionResponse,
  StepResult,
} from '../../features/auth/api'
import { useAuth } from '../../features/auth/auth-context'
import { Turnstile } from '../../features/auth/Turnstile'
import { toApiError } from '../../lib/api/errors'
import { cn } from '../../lib/cn'

type Step =
  | { kind: 'credentials' }
  | { kind: 'mfa'; stepToken: string }
  | { kind: 'setPassword'; stepToken: string }
  | { kind: 'enrolMfa'; stepToken: string }
  | { kind: 'recoveryCodes'; session: SessionResponse }

const PASSWORD_RULES = [
  'At least 12 characters – a passphrase of several words works well',
  'Not a common or previously leaked password',
  'Does not contain your email name or organisation name',
]

/**
 * Sign-in for both surfaces (Login & User Management spec 3.1/3.2/3.4):
 * credentials + CAPTCHA → (activation: new password → authenticator → recovery codes) or → 6-digit code.
 * Errors are shown as the API returns them: generic, never revealing which part was wrong.
 */
export function LoginPage({ surface }: { surface: LoginSurface }) {
  const { state, completeSignIn } = useAuth()
  const navigate = useNavigate()
  const location = useLocation()
  const [step, setStep] = useState<Step>({ kind: 'credentials' })

  const home = surface === 'CPanel' ? '/admin' : '/app'
  const from = (location.state as { from?: string } | null)?.from
  const target = from && from.startsWith(home) ? from : home

  const finish = useCallback(
    (session: SessionResponse) => {
      completeSignIn(session)
      navigate(target, { replace: true })
    },
    [completeSignIn, navigate, target],
  )

  const onStep = useCallback(
    (result: StepResult) => {
      if (result.next === 'Done') finish(result.session)
      else if (result.next === 'Mfa') setStep({ kind: 'mfa', stepToken: result.stepToken })
      else if (result.next === 'SetPassword')
        setStep({ kind: 'setPassword', stepToken: result.stepToken })
      else setStep({ kind: 'enrolMfa', stepToken: result.stepToken })
    },
    [finish],
  )

  const restart = useCallback(() => setStep({ kind: 'credentials' }), [])

  // Already signed in on the matching surface (and not in the middle of showing recovery codes).
  if (
    state.status === 'signedIn' &&
    step.kind !== 'recoveryCodes' &&
    (surface === 'Customer' || state.user.surface === 'CPanel')
  ) {
    return <Navigate to={home} replace />
  }

  return (
    <div className="space-y-6">
      <div className="text-center">
        {surface === 'CPanel' && (
          <p className="mb-3 inline-flex items-center gap-1.5 rounded-full border border-primary/25 bg-primary/5 px-3 py-1 text-[11px] font-semibold uppercase tracking-[0.14em] text-primary">
            <ShieldCheck className="size-3.5" aria-hidden="true" /> Internal Control Panel
          </p>
        )}
        {step.kind === 'credentials' ? (
          <>
            <h1 className="text-[22px] font-bold tracking-tight sm:text-[27px]">
              Attack Surface Monitoring (ASM)
            </h1>
            <p className="mt-2 text-[13px] text-muted-foreground sm:text-[15px]">
              Discover <span aria-hidden="true">·</span> Monitor <span aria-hidden="true">·</span>{' '}
              Protect Your External Attack Surface
            </p>
          </>
        ) : (
          <h1 className="text-[22px] font-bold tracking-tight">{TITLES[step.kind]}</h1>
        )}
      </div>

      {step.kind === 'credentials' && <CredentialsStep surface={surface} onStep={onStep} />}
      {step.kind === 'mfa' && (
        <MfaStep stepToken={step.stepToken} onDone={finish} onRestart={restart} />
      )}
      {step.kind === 'setPassword' && (
        <SetPasswordStep stepToken={step.stepToken} onStep={onStep} onRestart={restart} />
      )}
      {step.kind === 'enrolMfa' && (
        <EnrolMfaStep
          stepToken={step.stepToken}
          onDone={(session) => setStep({ kind: 'recoveryCodes', session })}
          onRestart={restart}
        />
      )}
      {step.kind === 'recoveryCodes' && (
        <RecoveryCodesStep
          codes={step.session.recoveryCodes ?? []}
          onContinue={() => finish(step.session)}
        />
      )}
    </div>
  )
}

const TITLES: Record<Step['kind'], string> = {
  credentials: 'Sign in',
  mfa: 'Two-step verification',
  setPassword: 'Create your password',
  enrolMfa: 'Set up your authenticator',
  recoveryCodes: 'Save your recovery codes',
}

// ─────────────────────────────── shared bits ───────────────────────────────

const inputClass =
  'h-12 w-full rounded-xl border border-input bg-surface px-4 text-[15px] placeholder:text-muted-foreground/80 transition-colors focus:border-primary focus:outline-none focus:ring-4 focus:ring-primary/10 disabled:opacity-60'

/** Input with an icon on the left (and optionally a button on the right), as in the brand sign-in design. */
function IconInput({
  icon: Icon,
  trailing,
  className,
  ...props
}: InputHTMLAttributes<HTMLInputElement> & { icon: typeof UserRound; trailing?: ReactNode }) {
  return (
    <div className="relative">
      <Icon
        className="pointer-events-none absolute left-4 top-1/2 size-5 -translate-y-1/2 text-muted-foreground"
        aria-hidden="true"
        strokeWidth={1.75}
      />
      <input
        className={cn(inputClass, 'pl-12', trailing ? 'pr-12' : undefined, className)}
        {...props}
      />
      {trailing}
    </div>
  )
}

function Field({
  label,
  children,
  hint,
}: {
  label: string
  children: ReactNode
  hint?: ReactNode
}) {
  return (
    <label className="block space-y-1.5">
      <span className="text-xs font-medium">{label}</span>
      {children}
      {hint}
    </label>
  )
}

function ErrorBox({ message }: { message: string | null }) {
  if (!message) return null
  return (
    <p
      role="alert"
      className="rounded-lg border border-critical/30 bg-critical/10 px-3 py-2 text-xs text-critical"
    >
      {message}
    </p>
  )
}

function SubmitButton({
  busy,
  children,
  disabled,
}: {
  busy: boolean
  children: ReactNode
  disabled?: boolean
}) {
  return (
    <button
      type="submit"
      disabled={busy || disabled}
      className="flex h-12 w-full items-center justify-center gap-2 rounded-xl bg-gradient-to-b from-[#e8262e] to-[#b3121a] text-[16px] font-semibold text-white shadow-[0_10px_24px_-10px_rgba(200,22,30,0.8)] transition hover:brightness-110 focus-visible:outline-none focus-visible:ring-4 focus-visible:ring-primary/25 disabled:cursor-not-allowed disabled:opacity-55"
    >
      {busy && <LoaderCircle className="size-4 animate-spin" aria-hidden="true" />}
      {children}
    </button>
  )
}

function messageFor(error: unknown): string {
  const apiError = toApiError(error)
  if (apiError.status === 429) {
    return apiError.retryAfterSeconds
      ? `Too many attempts. Try again in ${apiError.retryAfterSeconds} seconds.`
      : 'Too many attempts. Please wait a moment and try again.'
  }
  if (apiError.status === 0) return 'Cannot reach the server. Check your connection and try again.'
  if (apiError.status >= 500) return 'Something went wrong on our side. Please try again.'
  return apiError.detail ?? apiError.title
}

function isExpiredStep(error: unknown): boolean {
  return toApiError(error).code === 'step_expired'
}

function CodeInput({
  value,
  onChange,
  autoFocus,
}: {
  value: string
  onChange: (v: string) => void
  autoFocus?: boolean
}) {
  return (
    <input
      className={cn(inputClass, 'text-center font-mono text-lg tracking-[0.5em]')}
      inputMode="numeric"
      autoComplete="one-time-code"
      pattern="[0-9]{6}"
      maxLength={6}
      autoFocus={autoFocus}
      required
      value={value}
      onChange={(e) => onChange(e.target.value.replace(/\D/g, '').slice(0, 6))}
      aria-label="6-digit code"
      placeholder="000000"
    />
  )
}

// ─────────────────────────────── steps ───────────────────────────────

function CredentialsStep({
  surface,
  onStep,
}: {
  surface: LoginSurface
  onStep: (r: StepResult) => void
}) {
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [showPassword, setShowPassword] = useState(false)
  const [captchaToken, setCaptchaToken] = useState<string | null>(null)
  const [captchaKey, setCaptchaKey] = useState(0)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [showResetInfo, setShowResetInfo] = useState(false)

  async function submit(event: FormEvent) {
    event.preventDefault()
    if (!captchaToken) {
      setError('Please wait for the security check to finish, then try again.')
      return
    }

    setBusy(true)
    setError(null)
    try {
      onStep(await signInWithPassword(surface, { email: email.trim(), password, captchaToken }))
    } catch (err) {
      setError(messageFor(err))
      setPassword('')
      setCaptchaKey((k) => k + 1) // CAPTCHA tokens are single use
    } finally {
      setBusy(false)
    }
  }

  return (
    <form className="space-y-4" onSubmit={submit} noValidate>
      <label className="block">
        <span className="sr-only">{surface === 'CPanel' ? 'Admin email' : 'Email'}</span>
        <IconInput
          icon={UserRound}
          type="email"
          autoComplete="username"
          placeholder={surface === 'CPanel' ? 'Admin email' : 'Email address'}
          required
          maxLength={254}
          value={email}
          onChange={(e) => setEmail(e.target.value)}
          autoFocus
        />
      </label>

      <label className="block">
        <span className="sr-only">Password</span>
        <IconInput
          icon={LockKeyhole}
          type={showPassword ? 'text' : 'password'}
          autoComplete="current-password"
          placeholder="Password"
          required
          maxLength={1024}
          value={password}
          onChange={(e) => setPassword(e.target.value)}
          trailing={
            <button
              type="button"
              onClick={() => setShowPassword((v) => !v)}
              className="absolute right-3 top-1/2 grid size-8 -translate-y-1/2 place-items-center rounded-lg text-muted-foreground hover:text-foreground"
              aria-label={showPassword ? 'Hide password' : 'Show password'}
            >
              {showPassword ? (
                <Eye className="size-5" aria-hidden="true" />
              ) : (
                <EyeOff className="size-5" aria-hidden="true" />
              )}
            </button>
          }
        />
      </label>

      <div className="flex justify-end">
        <button
          type="button"
          className="text-sm font-medium text-primary hover:underline"
          onClick={() => setShowResetInfo((v) => !v)}
          aria-expanded={showResetInfo}
        >
          Forgot Password?
        </button>
      </div>

      {showResetInfo && (
        <p className="flex gap-2 rounded-xl border border-border bg-surface-2 px-3 py-2.5 text-xs text-muted-foreground">
          <Info className="mt-0.5 size-4 shrink-0 text-primary" aria-hidden="true" />
          {surface === 'CPanel'
            ? 'Ask another Super Admin to reset your access. Self-service reset by email is coming soon.'
            : 'Ask your organisation administrator to reset your access. Self-service reset by email is coming soon.'}
        </p>
      )}

      <Turnstile onToken={setCaptchaToken} resetKey={captchaKey} theme="light" />
      <ErrorBox message={error} />

      <SubmitButton busy={busy} disabled={!email || !password}>
        Login {!busy && <ArrowRight className="size-5" aria-hidden="true" />}
      </SubmitButton>
    </form>
  )
}

function MfaStep({
  stepToken,
  onDone,
  onRestart,
}: {
  stepToken: string
  onDone: (s: SessionResponse) => void
  onRestart: () => void
}) {
  const [useRecovery, setUseRecovery] = useState(false)
  const [code, setCode] = useState('')
  const [recoveryCode, setRecoveryCode] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)

  async function submit(event: FormEvent) {
    event.preventDefault()
    setBusy(true)
    setError(null)
    try {
      onDone(await verifyMfa(useRecovery ? { stepToken, recoveryCode } : { stepToken, code }))
    } catch (err) {
      if (isExpiredStep(err)) return onRestart()
      setError(messageFor(err))
      setCode('')
    } finally {
      setBusy(false)
    }
  }

  return (
    <form className="space-y-4" onSubmit={submit}>
      <p className="text-sm text-muted-foreground">
        {useRecovery
          ? 'Enter one of the recovery codes you saved. Each code works only once.'
          : 'Open your authenticator app and enter the 6-digit code for SolvoSky Defender.'}
      </p>

      {useRecovery ? (
        <Field label="Recovery code">
          <input
            className={cn(inputClass, 'font-mono uppercase')}
            autoComplete="off"
            maxLength={24}
            required
            autoFocus
            value={recoveryCode}
            onChange={(e) => setRecoveryCode(e.target.value)}
            placeholder="XXXX-XXXX-XXXX-XXXX"
          />
        </Field>
      ) : (
        <CodeInput value={code} onChange={setCode} autoFocus />
      )}

      <ErrorBox message={error} />
      <SubmitButton busy={busy} disabled={useRecovery ? !recoveryCode : code.length !== 6}>
        Verify
      </SubmitButton>

      <button
        type="button"
        className="w-full text-center text-xs text-primary hover:underline"
        onClick={() => {
          setUseRecovery((v) => !v)
          setError(null)
        }}
      >
        {useRecovery ? 'Use the authenticator app instead' : 'Lost your phone? Use a recovery code'}
      </button>
    </form>
  )
}

function SetPasswordStep({
  stepToken,
  onStep,
  onRestart,
}: {
  stepToken: string
  onStep: (r: StepResult) => void
  onRestart: () => void
}) {
  const [password, setPassword] = useState('')
  const [confirm, setConfirm] = useState('')
  const [show, setShow] = useState(false)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)

  const tooShort = [...password].length < 12
  const mismatch = confirm.length > 0 && confirm !== password

  async function submit(event: FormEvent) {
    event.preventDefault()
    if (tooShort || password !== confirm) return

    setBusy(true)
    setError(null)
    try {
      onStep(await setInitialPassword({ stepToken, newPassword: password }))
    } catch (err) {
      if (isExpiredStep(err)) return onRestart()
      const apiError = toApiError(err)
      setError(apiError.fieldErrors.newPassword?.join(' ') ?? messageFor(err))
    } finally {
      setBusy(false)
    }
  }

  return (
    <form className="space-y-4" onSubmit={submit}>
      <p className="text-sm text-muted-foreground">
        Your temporary password has been used. Choose your own password to continue.
      </p>

      <Field label="New password">
        <input
          className={inputClass}
          type={show ? 'text' : 'password'}
          autoComplete="new-password"
          required
          maxLength={128}
          autoFocus
          value={password}
          onChange={(e) => setPassword(e.target.value)}
        />
      </Field>
      <Field
        label="Confirm new password"
        hint={
          mismatch && <span className="text-xs text-critical">The passwords do not match.</span>
        }
      >
        <input
          className={inputClass}
          type={show ? 'text' : 'password'}
          autoComplete="new-password"
          required
          maxLength={128}
          value={confirm}
          onChange={(e) => setConfirm(e.target.value)}
        />
      </Field>

      <label className="flex items-center gap-2 text-xs text-muted-foreground">
        <input
          type="checkbox"
          className="accent-primary"
          checked={show}
          onChange={(e) => setShow(e.target.checked)}
        />
        Show passwords
      </label>

      <ul className="space-y-1 rounded-lg border border-border bg-surface-2 p-3 text-xs text-muted-foreground">
        {PASSWORD_RULES.map((rule, i) => (
          <li key={rule} className="flex gap-2">
            <Check
              className={cn(
                'mt-0.5 size-3.5 shrink-0',
                i === 0 && !tooShort ? 'text-emerald' : 'text-muted-foreground/50',
              )}
              aria-hidden="true"
            />
            {rule}
          </li>
        ))}
      </ul>

      <ErrorBox message={error} />
      <SubmitButton busy={busy} disabled={tooShort || password !== confirm}>
        Save password and continue
      </SubmitButton>
    </form>
  )
}

function EnrolMfaStep({
  stepToken,
  onDone,
  onRestart,
}: {
  stepToken: string
  onDone: (s: SessionResponse) => void
  onRestart: () => void
}) {
  const [enrolment, setEnrolment] = useState<MfaEnrolment | null>(null)
  const [code, setCode] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const started = useRef(false)

  // Exactly one secret per enrolment (React StrictMode runs effects twice in development).
  useEffect(() => {
    if (started.current) return
    started.current = true
    beginMfaEnrolment(stepToken)
      .then(setEnrolment)
      .catch((err: unknown) => (isExpiredStep(err) ? onRestart() : setError(messageFor(err))))
  }, [stepToken, onRestart])

  async function submit(event: FormEvent) {
    event.preventDefault()
    setBusy(true)
    setError(null)
    try {
      onDone(await confirmMfaEnrolment({ stepToken, code }))
    } catch (err) {
      if (isExpiredStep(err)) return onRestart()
      setError(messageFor(err))
      setCode('')
    } finally {
      setBusy(false)
    }
  }

  if (!enrolment) {
    return error ? (
      <ErrorBox message={error} />
    ) : (
      <p className="text-sm text-muted-foreground">Preparing your authenticator…</p>
    )
  }

  return (
    <form className="space-y-4" onSubmit={submit}>
      <ol className="list-decimal space-y-1 pl-4 text-sm text-muted-foreground">
        <li>Install Google Authenticator or Microsoft Authenticator on your phone.</li>
        <li>Scan this QR code (or enter the key below by hand).</li>
        <li>Enter the 6-digit code the app shows.</li>
      </ol>

      <div className="flex justify-center rounded-xl border border-border bg-white p-4">
        <QRCodeSVG
          value={enrolment.otpAuthUri}
          size={176}
          level="M"
          title="Authenticator QR code"
        />
      </div>

      <div className="rounded-lg border border-border bg-surface-2 p-3">
        <p className="mb-1 flex items-center gap-1.5 text-[10px] font-semibold uppercase tracking-wider text-muted-foreground">
          <KeyRound className="size-3" aria-hidden="true" /> Setup key (time based)
        </p>
        <p className="select-all break-all font-mono text-sm">{enrolment.manualKey}</p>
      </div>

      <CodeInput value={code} onChange={setCode} />
      <ErrorBox message={error} />
      <SubmitButton busy={busy} disabled={code.length !== 6}>
        Verify and activate
      </SubmitButton>
    </form>
  )
}

function RecoveryCodesStep({ codes, onContinue }: { codes: string[]; onContinue: () => void }) {
  const [saved, setSaved] = useState(false)
  const [copied, setCopied] = useState(false)
  const text = `SolvoSky Defender – recovery codes\nEach code works once. Keep them somewhere safe.\n\n${codes.join('\n')}\n`

  function download() {
    const url = URL.createObjectURL(new Blob([text], { type: 'text/plain' }))
    const link = document.createElement('a')
    link.href = url
    link.download = 'solvosky-recovery-codes.txt'
    link.click()
    URL.revokeObjectURL(url)
  }

  async function copy() {
    await navigator.clipboard.writeText(text)
    setCopied(true)
  }

  return (
    <div className="space-y-4">
      <p className="flex gap-2 rounded-lg border border-emerald/30 bg-emerald/10 px-3 py-2 text-xs text-emerald">
        <ShieldCheck className="size-4 shrink-0" aria-hidden="true" />
        Your account is active and protected with two-step verification.
      </p>
      <p className="text-sm text-muted-foreground">
        If you lose your phone, these codes are the only way to sign in without an administrator.
        They are shown
        <strong className="text-foreground"> only this once</strong>.
      </p>

      <ul className="grid grid-cols-2 gap-2 rounded-lg border border-border bg-surface-2 p-3 font-mono text-sm">
        {codes.map((code) => (
          <li key={code}>{code}</li>
        ))}
      </ul>

      <div className="flex gap-2">
        <Button variant="outline" size="sm" className="flex-1" onClick={() => void copy()}>
          {copied ? (
            <Check className="size-4" aria-hidden="true" />
          ) : (
            <Copy className="size-4" aria-hidden="true" />
          )}
          {copied ? 'Copied' : 'Copy'}
        </Button>
        <Button variant="outline" size="sm" className="flex-1" onClick={download}>
          <Download className="size-4" aria-hidden="true" /> Download
        </Button>
      </div>

      <label className="flex items-center gap-2 text-sm">
        <input
          type="checkbox"
          className="accent-primary"
          checked={saved}
          onChange={(e) => setSaved(e.target.checked)}
        />
        I have saved my recovery codes in a safe place
      </label>

      <Button className="w-full" disabled={!saved} onClick={onContinue}>
        Continue
      </Button>
    </div>
  )
}

/** Route components (lazy-loaded by the router). */
export function CustomerLoginPage() {
  return <LoginPage surface="Customer" />
}

export function AdminLoginPage() {
  return <LoginPage surface="CPanel" />
}
