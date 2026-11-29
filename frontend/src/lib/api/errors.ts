import { isAxiosError, isCancel } from 'axios'

/** RFC 9457 Problem Details as returned by the API (docs/foundation/05-error-handling.md). */
export interface ProblemDetails {
  type?: string
  title?: string
  status?: number
  detail?: string
  instance?: string
  code?: string
  traceId?: string
  errors?: Record<string, string[]>
}

interface ApiErrorInit {
  status: number
  code: string
  title: string
  detail?: string
  fieldErrors?: Record<string, string[]>
  traceId?: string
  retryAfterSeconds?: number
}

/** One error type for every failed API call, so pages handle errors the same way. */
export class ApiError extends Error {
  readonly status: number
  readonly code: string
  readonly title: string
  readonly detail?: string
  readonly fieldErrors: Record<string, string[]>
  readonly traceId?: string
  readonly retryAfterSeconds?: number

  constructor(init: ApiErrorInit) {
    super(init.detail ?? init.title)
    this.name = 'ApiError'
    this.status = init.status
    this.code = init.code
    this.title = init.title
    this.detail = init.detail
    this.fieldErrors = init.fieldErrors ?? {}
    this.traceId = init.traceId
    this.retryAfterSeconds = init.retryAfterSeconds
  }

  get isClientError(): boolean {
    return this.status >= 400 && this.status < 500
  }
}

function isProblemDetails(value: unknown): value is ProblemDetails {
  return typeof value === 'object' && value !== null && ('status' in value || 'title' in value)
}

function headerValue(headers: unknown, name: string): string | undefined {
  if (typeof headers !== 'object' || headers === null) {
    return undefined
  }

  const value: unknown = (headers as Record<string, unknown>)[name]
  return typeof value === 'string' ? value : undefined
}

function parseRetryAfter(value: string | undefined): number | undefined {
  const seconds = value ? Number.parseInt(value, 10) : NaN
  return Number.isFinite(seconds) && seconds > 0 ? seconds : undefined
}

/** Converts anything thrown by the API client into an {@link ApiError}. */
export function toApiError(error: unknown): ApiError {
  if (error instanceof ApiError) {
    return error
  }

  if (isCancel(error)) {
    return new ApiError({ status: 0, code: 'cancelled', title: 'Request cancelled' })
  }

  if (isAxiosError(error)) {
    const response = error.response
    if (!response) {
      return new ApiError({
        status: 0,
        code: error.code === 'ECONNABORTED' ? 'timeout' : 'network_error',
        title: 'Cannot reach the server',
        detail: 'Check your connection and try again.',
      })
    }

    const problem = isProblemDetails(response.data) ? response.data : undefined
    return new ApiError({
      status: response.status,
      code: problem?.code ?? `http_${response.status}`,
      title: problem?.title ?? response.statusText ?? 'Request failed',
      detail: problem?.detail,
      fieldErrors: problem?.errors,
      traceId: problem?.traceId ?? headerValue(response.headers, 'x-correlation-id'),
      retryAfterSeconds: parseRetryAfter(headerValue(response.headers, 'retry-after')),
    })
  }

  return new ApiError({ status: 0, code: 'unexpected_error', title: 'Something went wrong' })
}

/** User-facing message for an error (foundation 05 → "Frontend handling"). Never shows raw server internals. */
export function describeError(error: unknown): string {
  const apiError = toApiError(error)

  switch (apiError.status) {
    case 0:
      return apiError.detail ?? apiError.title
    case 401:
      return 'Your session has ended. Please sign in again.'
    case 403:
      return 'You do not have permission to do this.'
    case 404:
      return 'This item was not found.'
    case 429:
      return apiError.retryAfterSeconds
        ? `Too many requests. Try again in ${apiError.retryAfterSeconds} seconds.`
        : 'Too many requests. Please try again shortly.'
    default:
      if (apiError.status >= 500) {
        return 'An unexpected error occurred. Please try again.'
      }
      return apiError.detail ?? apiError.title
  }
}
