import { describe, expect, it } from 'vitest'
import { ApiError } from '../../lib/api/errors'
import { messageFor } from './auth-helpers'

const starting = 'The server is starting up. Please wait a moment and try again.'

describe('messageFor', () => {
  it('explains a slow start of the server instead of a connection problem', () => {
    expect(
      messageFor(new ApiError({ status: 0, code: 'timeout', title: 'Cannot reach the server' })),
    ).toBe(starting)
    for (const status of [502, 503, 504]) {
      expect(
        messageFor(new ApiError({ status, code: `http_${status}`, title: 'Bad Gateway' })),
      ).toBe(starting)
    }
  })

  it('keeps the connection message when the network is down', () => {
    expect(
      messageFor(
        new ApiError({ status: 0, code: 'network_error', title: 'Cannot reach the server' }),
      ),
    ).toBe('Cannot reach the server. Check your connection and try again.')
  })

  it('keeps the other messages unchanged', () => {
    expect(messageFor(new ApiError({ status: 500, code: 'internal_error', title: 'Error' }))).toBe(
      'Something went wrong on our side. Please try again.',
    )
    expect(
      messageFor(
        new ApiError({
          status: 401,
          code: 'invalid_credentials',
          title: 'Sign-in failed',
          detail: 'Wrong.',
        }),
      ),
    ).toBe('Wrong.')
  })
})
