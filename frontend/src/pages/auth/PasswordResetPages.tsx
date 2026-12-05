import { ArrowLeft, ArrowRight, CircleCheck, Mail, MailCheck, TriangleAlert } from 'lucide-react'
import { useEffect, useState } from 'react'
import type { FormEvent } from 'react'
import { Link } from 'react-router'
import { requestPasswordReset, resetPassword } from '../../features/auth/api'
import { Turnstile } from '../../features/auth/Turnstile'
import { toApiError } from '../../lib/api/errors'
import { messageFor, PASSWORD_MIN_LENGTH } from './auth-helpers'
import { ErrorBox, IconInput, NewPasswordFields, SubmitButton } from './auth-ui'

// Self-service password reset for customer accounts (spec 3, FR-AUTH-07, SEC-AUTH-09).
// The API never reveals whether an email exists; the reset link works once, for 30 minutes, and the next sign-in
// still needs the authenticator code.

function Heading({ title, text }: { title: string; text: string }) {
  return (
    <div className="text-center">
      <h1 className="text-[22px] font-bold tracking-tight">{title}</h1>
      <p className="mt-2 text-sm text-muted-foreground">{text}</p>
    </div>
  )
}

function BackToSignIn() {
  return (
    <p className="text-center">
      <Link
        to="/login"
        className="inline-flex items-center gap-1.5 text-sm font-medium text-primary hover:underline"
      >
        <ArrowLeft className="size-4" aria-hidden="true" /> Back to sign in
      </Link>
    </p>
  )
}

export function ForgotPasswordPage() {
  const [email, setEmail] = useState('')
  const [captchaToken, setCaptchaToken] = useState<string | null>(null)
  const [captchaKey, setCaptchaKey] = useState(0)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [sent, setSent] = useState<string | null>(null)

  async function submit(event: FormEvent) {
    event.preventDefault()
    if (!captchaToken) {
      setError('Please wait for the security check to finish, then try again.')
      return
    }

    setBusy(true)
    setError(null)
    try {
      setSent(await requestPasswordReset({ email: email.trim(), captchaToken }))
    } catch (err) {
      setError(messageFor(err))
      setCaptchaKey((k) => k + 1) // a CAPTCHA token works once
      setCaptchaToken(null)
    } finally {
      setBusy(false)
    }
  }

  if (sent) {
    return (
      <div className="space-y-6">
        <div className="mx-auto grid size-14 place-items-center rounded-2xl bg-primary/10 text-primary">
          <MailCheck className="size-7" aria-hidden="true" />
        </div>
        <Heading title="Check your inbox" text={sent} />
        <ul className="space-y-1.5 rounded-xl border border-border bg-surface-2 p-4 text-xs text-muted-foreground">
          <li>• The email comes from no-reply@solvosky.in – check your spam folder too.</li>
          <li>• Only the newest link works, and only once.</li>
          <li>• No email? Make sure you used the address your administrator invited.</li>
        </ul>
        <BackToSignIn />
      </div>
    )
  }

  return (
    <div className="space-y-6">
      <Heading
        title="Forgot your password?"
        text="Enter the email you sign in with. We will send you a link to choose a new password."
      />
      <form className="space-y-4" onSubmit={submit}>
        <label className="block">
          <span className="sr-only">Email address</span>
          <IconInput
            icon={Mail}
            type="email"
            autoComplete="username"
            placeholder="Email address"
            required
            maxLength={254}
            autoFocus
            value={email}
            onChange={(e) => setEmail(e.target.value)}
          />
        </label>

        <Turnstile
          onToken={setCaptchaToken}
          resetKey={captchaKey}
          action="forgot_password"
          theme="light"
        />
        <ErrorBox message={error} />

        <SubmitButton busy={busy} disabled={!email}>
          Send reset link {!busy && <ArrowRight className="size-5" aria-hidden="true" />}
        </SubmitButton>
      </form>
      <BackToSignIn />
    </div>
  )
}

/** Reads the token from the link (#token=…) once and removes it from the address bar and browser history. */
function useResetToken(): string | null {
  const [token] = useState(() => {
    const value = new URLSearchParams(window.location.hash.slice(1)).get('token')
    return value && value.length >= 20 && value.length <= 200 ? value : null
  })

  useEffect(() => {
    if (window.location.hash) {
      window.history.replaceState(window.history.state, '', window.location.pathname)
    }
  }, [])

  return token
}

export function ResetPasswordPage() {
  const token = useResetToken()
  const [password, setPassword] = useState('')
  const [confirm, setConfirm] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [linkInvalid, setLinkInvalid] = useState(token === null)
  const [done, setDone] = useState(false)

  const tooShort = [...password].length < PASSWORD_MIN_LENGTH

  async function submit(event: FormEvent) {
    event.preventDefault()
    if (!token || tooShort || password !== confirm) return

    setBusy(true)
    setError(null)
    try {
      await resetPassword({ token, newPassword: password })
      setDone(true)
    } catch (err) {
      const apiError = toApiError(err)
      if (apiError.code === 'reset_link_invalid') setLinkInvalid(true)
      else setError(apiError.fieldErrors.newPassword?.join(' ') ?? messageFor(err))
    } finally {
      setBusy(false)
    }
  }

  if (done) {
    return (
      <div className="space-y-6">
        <div className="mx-auto grid size-14 place-items-center rounded-2xl bg-emerald/10 text-emerald">
          <CircleCheck className="size-7" aria-hidden="true" />
        </div>
        <Heading
          title="Password changed"
          text="You have been signed out on every device. Sign in with your new password and the code from your authenticator app."
        />
        <Link
          to="/login"
          className="flex h-12 w-full items-center justify-center gap-2 rounded-xl bg-gradient-to-b from-[#e8262e] to-[#b3121a] text-[16px] font-semibold text-white"
        >
          Sign in <ArrowRight className="size-5" aria-hidden="true" />
        </Link>
      </div>
    )
  }

  if (linkInvalid) {
    return (
      <div className="space-y-6">
        <div className="mx-auto grid size-14 place-items-center rounded-2xl bg-amber/10 text-amber">
          <TriangleAlert className="size-7" aria-hidden="true" />
        </div>
        <Heading
          title="This link no longer works"
          text="Reset links work once and expire after 30 minutes. Only the newest link you requested is valid."
        />
        <Link
          to="/forgot-password"
          className="flex h-12 w-full items-center justify-center gap-2 rounded-xl bg-gradient-to-b from-[#e8262e] to-[#b3121a] text-[16px] font-semibold text-white"
        >
          Request a new link
        </Link>
        <BackToSignIn />
      </div>
    )
  }

  return (
    <div className="space-y-6">
      <Heading
        title="Choose a new password"
        text="After saving, you are signed out everywhere. Your authenticator app stays the same."
      />
      <form className="space-y-4" onSubmit={submit}>
        <NewPasswordFields
          password={password}
          confirm={confirm}
          onPassword={setPassword}
          onConfirm={setConfirm}
          autoFocus
        />
        <ErrorBox message={error} />
        <SubmitButton busy={busy} disabled={tooShort || password !== confirm}>
          Save new password
        </SubmitButton>
      </form>
      <BackToSignIn />
    </div>
  )
}
