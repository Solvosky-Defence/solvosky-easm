import { AxiosError, AxiosHeaders } from 'axios'
import type { AxiosResponse, InternalAxiosRequestConfig } from 'axios'
import { describe, expect, it } from 'vitest'
import { ApiError, describeError, toApiError } from './errors'

function axiosErrorWith(
  status: number,
  data: unknown,
  headers: Record<string, string> = {},
): AxiosError {
  const config = { headers: new AxiosHeaders() } as InternalAxiosRequestConfig
  const response = {
    status,
    statusText: 'Status',
    data,
    headers,
    config,
  } as AxiosResponse
  return new AxiosError('Request failed', 'ERR_BAD_RESPONSE', config, null, response)
}

describe('toApiError', () => {
  it('reads Problem Details from the API', () => {
    const error = toApiError(
      axiosErrorWith(400, {
        status: 400,
        title: 'Validation failed',
        detail: 'One or more fields are invalid.',
        code: 'validation_failed',
        traceId: 'abc-123',
        errors: { domain: ['Enter a valid domain.'] },
      }),
    )

    expect(error).toBeInstanceOf(ApiError)
    expect(error.status).toBe(400)
    expect(error.code).toBe('validation_failed')
    expect(error.traceId).toBe('abc-123')
    expect(error.fieldErrors.domain).toEqual(['Enter a valid domain.'])
    expect(error.isClientError).toBe(true)
  })

  it('reads Retry-After for rate limiting', () => {
    const error = toApiError(
      axiosErrorWith(
        429,
        { status: 429, title: 'Too many requests', code: 'rate_limited' },
        { 'retry-after': '42' },
      ),
    )

    expect(error.retryAfterSeconds).toBe(42)
    expect(describeError(error)).toBe('Too many requests. Try again in 42 seconds.')
  })

  it('treats a missing response as a network error', () => {
    const config = { headers: new AxiosHeaders() } as InternalAxiosRequestConfig
    const error = toApiError(new AxiosError('Network Error', 'ERR_NETWORK', config))

    expect(error.status).toBe(0)
    expect(error.code).toBe('network_error')
  })

  it('never shows server details for 500 errors', () => {
    const error = toApiError(
      axiosErrorWith(500, {
        status: 500,
        title: 'An unexpected error occurred.',
        detail: 'NullReferenceException at ...',
      }),
    )

    expect(describeError(error)).toBe('An unexpected error occurred. Please try again.')
  })

  it('handles non-HTTP errors', () => {
    expect(toApiError(new Error('boom')).code).toBe('unexpected_error')
  })
})
