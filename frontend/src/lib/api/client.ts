import axios from 'axios'
import type { AxiosError, InternalAxiosRequestConfig } from 'axios'
import { toApiError } from './errors'

declare module 'axios' {
  interface AxiosRequestConfig {
    /** Do not try a token refresh when this call returns 401 (sign-in endpoints, the refresh call itself). */
    skipAuthRefresh?: boolean
    /** Internal: request already retried once after a refresh. */
    _retried?: boolean
  }
}

/**
 * The single HTTP client (docs/foundation/15 → "API client").
 * - Same-origin base URL; the Vite dev server proxies /api to the backend.
 * - Every request gets an X-Correlation-Id so a problem can be traced end to end in the API logs.
 * - The access token lives in memory only (never localStorage) and is added as a Bearer header.
 * - On 401 the client refreshes the session once (single request shared by all callers) and retries.
 * - Every failure is converted to ApiError (status, code, detail, field errors, traceId).
 */
export const apiClient = axios.create({
  baseURL: '/api/v1',
  // The hosted API sleeps when nobody uses it and needs up to about a minute to start again; Vercel's proxy waits
  // up to 120 s. Waiting as long keeps the first sign-in after a quiet period from failing.
  timeout: 120_000,
  withCredentials: true,
  headers: { Accept: 'application/json' },
})

interface AuthHooks {
  getAccessToken: () => string | null
  /** Returns a new access token, or null when the session cannot be renewed. */
  refresh: () => Promise<string | null>
  onSessionEnded: () => void
}

let authHooks: AuthHooks | null = null

/** Called once by the AuthProvider; keeps this module free of React and of the auth feature. */
export function configureApiAuth(hooks: AuthHooks): void {
  authHooks = hooks
}

apiClient.interceptors.request.use((config) => {
  config.headers.set('X-Correlation-Id', crypto.randomUUID())

  const token = authHooks?.getAccessToken()
  if (token && !config.headers.has('Authorization')) {
    config.headers.set('Authorization', `Bearer ${token}`)
  }

  return config
})

apiClient.interceptors.response.use(
  (response) => response,
  async (error: unknown) => {
    const axiosError = error as AxiosError
    const config = axiosError.config as InternalAxiosRequestConfig | undefined

    if (
      axios.isAxiosError(error) &&
      error.response?.status === 401 &&
      config &&
      !config.skipAuthRefresh &&
      !config._retried &&
      authHooks
    ) {
      const token = await authHooks.refresh()
      if (token) {
        config._retried = true
        config.headers.set('Authorization', `Bearer ${token}`)
        return apiClient(config)
      }

      authHooks.onSessionEnded()
    }

    return Promise.reject(toApiError(error))
  },
)

/** Reads a cookie value (used only for the CSRF double-submit token, which is not secret by itself). */
export function readCookie(name: string): string | undefined {
  return document.cookie
    .split(';')
    .map((part) => part.trim())
    .find((part) => part.startsWith(`${name}=`))
    ?.slice(name.length + 1)
}
