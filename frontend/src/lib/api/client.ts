import axios from 'axios'
import { toApiError } from './errors'

/**
 * The single HTTP client (docs/foundation/15 → "API client").
 * - Same-origin base URL; the Vite dev server proxies /api to the backend.
 * - Every request gets an X-Correlation-Id so a problem can be traced end to end in the API logs.
 * - Every failure is converted to ApiError (status, code, detail, field errors, traceId).
 * Phase B adds: in-memory access token (never localStorage), one automatic refresh on 401, and
 * X-Organization-Id for Super Admins working inside an organisation.
 */
export const apiClient = axios.create({
  baseURL: '/api/v1',
  timeout: 15_000,
  withCredentials: true,
  headers: { Accept: 'application/json' },
})

apiClient.interceptors.request.use((config) => {
  config.headers.set('X-Correlation-Id', crypto.randomUUID())
  return config
})

apiClient.interceptors.response.use(
  (response) => response,
  (error: unknown) => Promise.reject(toApiError(error)),
)
