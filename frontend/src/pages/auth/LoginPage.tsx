import {
  ArrowRight,
  Check,
  Copy,
  Download,
  Eye,
  EyeOff,
  Info,
  KeyRound,
  LockKeyhole,
  ShieldCheck,
  UserRound,
} from 'lucide-react'
import { QRCodeSVG } from 'qrcode.react'
import { useCallback, useEffect, useRef, useState } from 'react'
import type { FormEvent } from 'react'
import { Link, Navigate, useLocation, useNavigate } from 'react-router'
import { Button } from '../../components/ui/Button'
import {
  beginMfaEnrolment,
  confirmMfaEnrolment,
  requestLostAuthenticatorCode,
  setInitialPassword,
  signInWithPassword,
  verifyLostAuthenticatorCode,
  verifyMfa,
} from '../../features/auth/api'
import type {
  LoginSurface,
  LostAuthenticatorChallenge,
  MfaEnrolment,
  SessionResponse,
  StepResult,
} from '../../features/auth/api'
import { useAuth } from '../../features/auth/auth-context'
import { Turnstile } from '../../features/auth/Turnstile'
import { toApiError } from '../../lib/api/errors'
import { wakeServer } from '../../lib/api/wake'
import { cn } from '../../lib/cn'
import { inputClass, messageFor, PASSWORD_MIN_LENGTH } from './auth-helpers'
import { ErrorBox, Field, IconInput, NewPasswordFields, SubmitButton } from './auth-ui'

type Step =
  | { kind: 'credentials' }
  | { kind: 'mfa'; stepToken: string }
  | { kind: 'lostAuthenticator'; stepToken: string }
  | { kind: 'setPassword'; stepToken: string }
  | { kind: 'enrolMfa'; stepToken: string }
  | { kind: 'recoveryCodes'; session: SessionResponse }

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

  // Start the API while the person types, in case it was asleep (free hosting sleeps after 15 quiet minutes).
  useEffect(() => {
    wakeServer()
  }, [])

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
        <MfaStep
          stepToken={step.stepToken}
          onDone={finish}
          onRestart={restart}
          onLost={
            surface === 'Customer'
              ? () => setStep({ kind: 'lostAuthenticator', stepToken: step.stepToken })
              : undefined
          }
        />
      )}
      {step.kind === 'lostAuthenticator' && (
        <LostAuthenticatorStep stepToken={step.stepToken} onStep={onStep} onRestart={restart} />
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
  lostAuthenticator: 'Lost your authenticator?',
  setPassword: 'Create your password',
  enrolMfa: 'Set up your authenticator',
  recoveryCodes: 'Save your recovery codes',
}

// ─────────────────────────────── shared bits ───────────────────────────────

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
        {surface === 'Customer' ? (
          <Link to="/forgot-password" className="text-sm font-medium text-primary hover:underline">
            Forgot Password?
          </Link>
        ) : (
          <button
            type="button"
            className="text-sm font-medium text-primary hover:underline"
            onClick={() => setShowResetInfo((v) => !v)}
            aria-expanded={showResetInfo}
          >
            Forgot Password?
          </button>
        )}
      </div>

      {surface === 'CPanel' && showResetInfo && (
        <p className="flex gap-2 rounded-xl border border-border bg-surface-2 px-3 py-2.5 text-xs text-muted-foreground">
          <Info className="mt-0.5 size-4 shrink-0 text-primary" aria-hidden="true" />
          Super Admin passwords are not reset by email. Ask the platform operator to reset your
          access.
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
  onLost,
}: {
  stepToken: string
  onDone: (s: SessionResponse) => void
  onRestart: () => void
  /** Customer sign-in only: switch to "get a code by email". */
  onLost?: () => void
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
      {onLost && (
        <button
          type="button"
          className="w-full text-center text-xs text-primary hover:underline"
          onClick={onLost}
        >
          No recovery codes? Get a code by email
        </button>
      )}
    </form>
  )
}

/**
 * "Lost your authenticator?" (customer accounts): a one-time code goes to the account's email; after entering it the
 * old authenticator is removed, every other session ends and the person sets up a new authenticator straight away.
 */
function LostAuthenticatorStep({
  stepToken,
  onStep,
  onRestart,
}: {
  stepToken: string
  onStep: (r: StepResult) => void
  onRestart: () => void
}) {
  const [challenge, setChallenge] = useState<LostAuthenticatorChallenge | null>(null)
  const [code, setCode] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [resent, setResent] = useState(false)

  async function send() {
    setBusy(true)
    setError(null)
    try {
      setChallenge(await requestLostAuthenticatorCode(challenge?.stepToken ?? stepToken))
      setResent(challenge !== null)
      setCode('')
    } catch (err) {
      if (isExpiredStep(err)) return onRestart()
      setError(messageFor(err))
    } finally {
      setBusy(false)
    }
  }

  async function verify(event: FormEvent) {
    event.preventDefault()
    if (!challenge) return
    setBusy(true)
    setError(null)
    try {
      onStep(await verifyLostAuthenticatorCode({ stepToken: challenge.stepToken, code }))
    } catch (err) {
      if (isExpiredStep(err)) return onRestart()
      setError(messageFor(err))
      setCode('')
    } finally {
      setBusy(false)
    }
  }

  if (!challenge) {
    return (
      <div className="space-y-4">
        <p className="text-sm text-muted-foreground">
          We will email a 6-digit code to the address you sign in with. After you enter it, you set
          up a new authenticator app.
        </p>
        <ul className="list-disc space-y-1 pl-5 text-xs text-muted-foreground">
          <li>Your old authenticator and recovery codes stop working.</li>
          <li>You are signed out on every other device.</li>
        </ul>
        <ErrorBox message={error} />
        <button
          type="button"
          onClick={() => void send()}
          disabled={busy}
          className="flex h-12 w-full items-center justify-center gap-2 rounded-xl bg-gradient-to-b from-[#e8262e] to-[#b3121a] text-[16px] font-semibold text-white disabled:opacity-55"
        >
          {busy ? 'Sending…' : 'Email me a code'}
        </button>
        <button
          type="button"
          className="w-full text-center text-xs text-primary hover:underline"
          onClick={onRestart}
        >
          Back to sign in
        </button>
      </div>
    )
  }

  return (
    <form className="space-y-4" onSubmit={verify}>
      <p className="text-sm text-muted-foreground">
        {resent ? 'A new code was sent to ' : 'We sent a code to '}
        <strong className="text-foreground">{challenge.maskedEmail}</strong>. It is valid for 10
        minutes and may take a moment to arrive – check your spam folder too.
      </p>
      <CodeInput value={code} onChange={setCode} autoFocus />
      <ErrorBox message={error} />
      <SubmitButton busy={busy} disabled={code.length !== 6}>
        Verify and set up new authenticator
      </SubmitButton>
      <button
        type="button"
        className="w-full text-center text-xs text-primary hover:underline disabled:opacity-50"
        disabled={busy}
        onClick={() => void send()}
      >
        Send a new code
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
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)

  const tooShort = [...password].length < PASSWORD_MIN_LENGTH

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

      <NewPasswordFields
        password={password}
        confirm={confirm}
        onPassword={setPassword}
        onConfirm={setConfirm}
        autoFocus
      />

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
        If you lose your phone, sign in with one of these codes (or get a code by email). They are
        shown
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
