import { apiClient, readCookie } from '../../lib/api/client'

// Types mirror the API contracts (AuthController, Login & User Management spec v1.0).

export type LoginSurface = 'Customer' | 'CPanel'
export type UserRole = 'SuperAdmin' | 'OrgAdmin' | 'Analyst'
export type NextStep = 'Mfa' | 'SetPassword' | 'EnrolMfa' | 'Done'

/**
 * Result of a sign-in or activation step. With `next: 'Done'` the session is included (only when the API does not
 * require the authenticator step – Development); otherwise `stepToken` carries on to the next step.
 */
// The API omits empty (null) fields, so they are optional here.
export type StepResult =
  | {
      next: 'Mfa' | 'SetPassword' | 'EnrolMfa'
      stepToken: string
      expiresAt: string
      session?: undefined
    }
  | { next: 'Done'; stepToken?: undefined; expiresAt?: undefined; session: SessionResponse }

export interface SignedInUser {
  id: string
  displayName: string
  email: string
  role: UserRole
  organizationId?: string
  surface: LoginSurface
}

export interface SessionResponse {
  accessToken: string
  accessTokenExpiresAt: string
  user: SignedInUser
  /** Only right after authenticator set-up – shown once. */
  recoveryCodes?: string[]
}

export interface MfaEnrolment {
  otpAuthUri: string
  manualKey: string
  digits: number
  periodSeconds: number
}

export const CSRF_COOKIE = 'ssd_csrf'

// Sign-in endpoints return 401 for wrong credentials: never treat that as an expired session.
const noRefresh = { skipAuthRefresh: true }

export async function signInWithPassword(
  surface: LoginSurface,
  body: { email: string; password: string; captchaToken: string },
): Promise<StepResult> {
  const url = surface === 'CPanel' ? 'auth/admin/login' : 'auth/login'
  return (await apiClient.post<StepResult>(url, body, noRefresh)).data
}

export async function verifyMfa(body: {
  stepToken: string
  code?: string
  recoveryCode?: string
}): Promise<SessionResponse> {
  return (await apiClient.post<SessionResponse>('auth/mfa/verify', body, noRefresh)).data
}

export async function setInitialPassword(body: {
  stepToken: string
  newPassword: string
}): Promise<StepResult> {
  return (await apiClient.post<StepResult>('auth/activation/password', body, noRefresh)).data
}

export async function beginMfaEnrolment(stepToken: string): Promise<MfaEnrolment> {
  return (await apiClient.post<MfaEnrolment>('auth/activation/mfa/setup', { stepToken }, noRefresh))
    .data
}

export async function confirmMfaEnrolment(body: {
  stepToken: string
  code: string
}): Promise<SessionResponse> {
  return (await apiClient.post<SessionResponse>('auth/activation/mfa/confirm', body, noRefresh))
    .data
}

let refreshInFlight: Promise<SessionResponse> | null = null

/**
 * Renews the session from the httpOnly refresh cookie. Shared by all callers: refresh tokens are single-use,
 * and two parallel refreshes would look like token theft and end the session.
 */
export function refreshSession(): Promise<SessionResponse> {
  refreshInFlight ??= apiClient
    .post<SessionResponse>('auth/refresh', null, {
      ...noRefresh,
      headers: { 'X-CSRF-Token': readCookie(CSRF_COOKIE) ?? '' },
    })
    .then((response) => response.data)
    .finally(() => {
      refreshInFlight = null
    })

  return refreshInFlight
}

export async function signOut(): Promise<void> {
  await apiClient.post('auth/logout', null, {
    ...noRefresh,
    headers: { 'X-CSRF-Token': readCookie(CSRF_COOKIE) ?? '' },
  })
}

/** True when a session cookie pair probably exists (the refresh cookie itself is not readable). */
export function hasSessionCookie(): boolean {
  return Boolean(readCookie(CSRF_COOKIE))
}

/** "Forgot password". Always succeeds with the same message – it never reveals whether the email exists. */
export async function requestPasswordReset(body: {
  email: string
  captchaToken: string
}): Promise<string> {
  return (await apiClient.post<{ message: string }>('auth/password/forgot', body, noRefresh)).data
    .message
}

/** Sets a new password with the token from the reset link. Ends every session; does not sign in. */
export async function resetPassword(body: { token: string; newPassword: string }): Promise<void> {
  await apiClient.post('auth/password/reset', body, noRefresh)
}

export interface LostAuthenticatorChallenge {
  stepToken: string
  maskedEmail: string
  expiresAt: string
}

/** "Lost your authenticator?": emails a one-time code (customer accounts). Pass the current step token. */
export async function requestLostAuthenticatorCode(
  stepToken: string,
): Promise<LostAuthenticatorChallenge> {
  return (
    await apiClient.post<LostAuthenticatorChallenge>('auth/mfa/lost', { stepToken }, noRefresh)
  ).data
}

/** Verifies the emailed code; the result continues with setting up a new authenticator. */
export async function verifyLostAuthenticatorCode(body: {
  stepToken: string
  code: string
}): Promise<StepResult> {
  return (await apiClient.post<StepResult>('auth/mfa/lost/verify', body, noRefresh)).data
}
