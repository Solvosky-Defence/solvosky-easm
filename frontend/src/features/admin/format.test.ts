import { describe, expect, it } from 'vitest'
import { ApiError } from '../../lib/api/errors'
import {
  PLAN_DEFAULTS,
  apiMessage,
  checkIdentifier,
  csvCell,
  formatDate,
  formatDateTime,
  formatMoney,
  identifierPlaceholder,
  initials,
  invitationLine,
  isDomain,
  isEmail,
  remainingLabel,
  termEnd,
} from './format'
import type { AdminUser } from './api'

describe('termEnd', () => {
  it('matches the API rules for each term', () => {
    expect(termEnd('2026-11-30', 'Trial')).toBe('2026-12-15')
    expect(termEnd('2026-11-30', 'Trial', 30)).toBe('2026-12-30')
    expect(termEnd('2026-11-30', 'OneYear')).toBe('2027-11-30')
    expect(termEnd('2026-11-30', 'ThreeYears')).toBe('2029-11-30')
  })

  it('moves 29 February to 28 February like .NET AddYears', () => {
    expect(termEnd('2028-02-29', 'OneYear')).toBe('2029-02-28')
  })

  it('returns no end date for custom terms or invalid input', () => {
    expect(termEnd('2026-11-30', 'Custom')).toBe('')
    expect(termEnd('30/11/2026', 'OneYear')).toBe('')
    expect(termEnd('', 'Trial')).toBe('')
  })
})

describe('plan defaults', () => {
  it('match the API PlanDefaults', () => {
    expect(PLAN_DEFAULTS.Starter).toEqual({ orgAdmins: 1, analysts: 4, identifiers: 10 })
    expect(PLAN_DEFAULTS.Professional).toEqual({ orgAdmins: 1, analysts: 24, identifiers: 100 })
    expect(PLAN_DEFAULTS.Enterprise).toEqual({ orgAdmins: 5, analysts: 95, identifiers: 1000 })
  })
})

describe('labels and formatting', () => {
  it('describes the remaining subscription time', () => {
    expect(remainingLabel(12)).toBe('12 days remaining')
    expect(remainingLabel(0)).toBe('Ends today')
    expect(remainingLabel(-3)).toBe('Expired 3 days ago')
  })

  it('never shows "Invalid Date" for missing or broken values', () => {
    expect(formatDate(null)).toBe('Not recorded')
    expect(formatDate('not-a-date')).toBe('Not recorded')
    expect(formatDateTime(undefined)).toBe('Not recorded')
    expect(formatDateTime('garbage')).toBe('Not recorded')
    expect(formatMoney(null)).toBe('Not set')
  })

  it('builds initials from the first two words', () => {
    expect(initials('Priya  Mehta Rao')).toBe('PM')
    expect(initials('acme')).toBe('A')
    expect(initials('   ')).toBe('')
  })
})

describe('csvCell', () => {
  it('quotes values and doubles quotes', () => {
    expect(csvCell('Look-alike "bank" page')).toBe('"Look-alike ""bank"" page"')
  })

  it.each(['=HYPERLINK("http://evil")', '+1+1', '-2+3', '@SUM(A1)', '\tcmd', '\rcmd'])(
    'neutralises formula-like value %j (CSV injection)',
    (value) => {
      expect(csvCell(value).startsWith(`"'`)).toBe(true)
    },
  )

  it('leaves ordinary text unchanged', () => {
    expect(csvCell('https://phish.example.net/login')).toBe('"https://phish.example.net/login"')
  })
})

describe('identifier checks', () => {
  it('accepts domains and rejects URLs or paths', () => {
    expect(isDomain('sub.example.co.in')).toBe(true)
    expect(isDomain('https://example.com')).toBe(false)
    expect(isDomain('example.com/path')).toBe(false)
    expect(isDomain('localhost')).toBe(false)
  })

  it('accepts e-mail addresses with a real domain only', () => {
    expect(isEmail('soc@example.com')).toBe(true)
    expect(isEmail('a@b@example.com')).toBe(false)
    expect(isEmail('a b@example.com')).toBe(false)
    expect(isEmail('soc@localhost')).toBe(false)
  })

  it.each([
    ['domain', 'example.com', true],
    ['domain', 'http://example.com', false],
    ['public-ip', '203.0.113.10', true],
    ['public-ip', '2001:db8::1', true],
    ['public-ip', '256.1.1.1', false],
    ['public-ip', '01.2.3.4', false],
    ['https-url', 'https://www.linkedin.com/company/acme', true],
    ['https-url', 'http://www.linkedin.com/company/acme', false],
    ['https-url', 'https://user:pass@example.com', false],
    ['https-url:linkedin.com', 'https://www.linkedin.com/company/acme', true],
    ['https-url:linkedin.com', 'https://linkedin.com.evil.net/x', false],
    ['email', 'brand@example.com', true],
    ['keyword', 'Acme Pay', true],
    ['keyword', 'A', false],
    ['bin', '411111', true],
    ['bin', '41111111', true],
    ['bin', '4111111', false],
  ])('%s rule: %j valid = %s', (rule, value, valid) => {
    expect(checkIdentifier(rule, value) === null).toBe(valid)
  })

  it('requires a value and trims it', () => {
    expect(checkIdentifier('domain', '   ')).toBe('Enter a value.')
    expect(checkIdentifier('domain', '  example.com  ')).toBeNull()
  })

  it('leaves unknown rules to the API', () => {
    expect(checkIdentifier('future-rule', 'anything')).toBeNull()
    expect(identifierPlaceholder('future-rule')).toBe('')
    expect(identifierPlaceholder('https-url:linkedin.com')).toBe('https://linkedin.com/…')
  })
})

describe('apiMessage', () => {
  it('shows field errors first', () => {
    const error = new ApiError({
      status: 400,
      code: 'validation_failed',
      title: 'Invalid',
      fieldErrors: { name: ['Name is required.'], plan: ['Pick a plan.'] },
    })
    expect(apiMessage(error)).toBe('Name is required. Pick a plan.')
  })

  it('shows the business-rule detail for 4xx errors', () => {
    const error = new ApiError({
      status: 422,
      code: 'seat_allowance_reached',
      title: 'Seat allowance reached',
      detail: 'Raise the allowance first.',
    })
    expect(apiMessage(error)).toBe('Raise the allowance first.')
  })

  it('never shows server internals for 5xx errors', () => {
    const error = new ApiError({
      status: 500,
      code: 'server_error',
      title: 'Npgsql.PostgresException',
      detail: 'relation "x" violates …',
    })
    expect(apiMessage(error)).toBe('Something went wrong on the server. Please try again.')
  })

  it('explains network failures', () => {
    expect(
      apiMessage(
        new ApiError({ status: 0, code: 'network_error', title: 'Cannot reach the server' }),
      ),
    ).toMatch(/Cannot reach the server/)
  })
})

describe('invitationLine', () => {
  const user: AdminUser = {
    id: 'u-1',
    name: 'Priya',
    email: 'priya@example.com',
    role: 'Analyst',
    status: 'PendingInvitation',
    invitationCount: 2,
    mfaEnabled: false,
    createdAt: '2026-11-30T06:00:00Z',
  }

  it('leaves out the e-mail part when e-mail delivery is off', () => {
    expect(invitationLine(user)).toBe('Invited · 2×')
  })

  it('shows the delivery status, and the error code only on failure', () => {
    expect(invitationLine({ ...user, invitationEmailStatus: 'Sent' })).toBe(
      'Invited · 2× · e-mail sent',
    )
    expect(
      invitationLine({
        ...user,
        invitationEmailStatus: 'Failed',
        invitationEmailError: 'smtp_auth_failed',
      }),
    ).toBe('Invited · 2× · e-mail failed – resend (smtp_auth_failed)')
    expect(
      invitationLine({
        ...user,
        invitationEmailStatus: 'Retrying',
        invitationEmailError: 'smtp_timeout',
      }),
    ).toBe('Invited · 2× · e-mail retrying')
  })
})
