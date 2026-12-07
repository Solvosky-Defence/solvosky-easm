import { toApiError } from '../../lib/api/errors'

// Text and styles shared by the sign-in, activation and password-reset pages.

export const PASSWORD_RULES = [
  'At least 12 characters – a passphrase of several words works well',
  'Not a common or previously leaked password',
  'Does not contain your email name or organisation name',
]

export const PASSWORD_MIN_LENGTH = 12

export const inputClass =
  'h-12 w-full rounded-xl border border-input bg-surface px-4 text-[15px] placeholder:text-muted-foreground/80 transition-colors focus:border-primary focus:outline-none focus:ring-4 focus:ring-primary/10 disabled:opacity-60'

/** Input with an icon on the left (and optionally a button on the right), as in the brand sign-in design. */

/** Message for a failed auth call: rate limits, network and server errors in plain words, otherwise the API text. */
export function messageFor(error: unknown): string {
  const apiError = toApiError(error)
  if (apiError.status === 429) {
    return apiError.retryAfterSeconds
      ? `Too many attempts. Try again in ${apiError.retryAfterSeconds} seconds.`
      : 'Too many attempts. Please wait a moment and try again.'
  }
  if (apiError.code === 'timeout' || [502, 503, 504].includes(apiError.status)) {
    return 'The server is starting up. Please wait a moment and try again.'
  }
  if (apiError.status === 0) return 'Cannot reach the server. Check your connection and try again.'
  if (apiError.status >= 500) return 'Something went wrong on our side. Please try again.'
  return apiError.detail ?? apiError.title
}
