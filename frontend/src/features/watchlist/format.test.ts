import { describe, expect, it } from 'vitest'
import {
  countText,
  formatDay,
  isAddressType,
  isNameType,
  locationText,
  moreText,
  monitorSince,
  monitorStatus,
  networkText,
  notScannedReason,
} from './format'

describe('watch list format', () => {
  it('shows counts in Indian grouping and a dash when a type has none', () => {
    expect(countText(1234567)).toBe('12,34,567')
    expect(countText(0)).toBe('0')
    expect(countText(null)).toBe('—')
    expect(countText(undefined)).toBe('—')
  })

  it('joins location and network parts, skipping empty ones', () => {
    expect(locationText('Mumbai', 'India')).toBe('Mumbai, India')
    expect(locationText(null, 'India')).toBe('India')
    expect(locationText(' ', null)).toBe('—')
    expect(networkText('AS15169', 'Google LLC')).toBe('AS15169 · Google LLC')
    expect(networkText(undefined, undefined)).toBe('—')
  })

  it('says how many hosts were not listed', () => {
    expect(moreText(10, 12)).toBe('+2 more')
    expect(moreText(3, 3)).toBeUndefined()
  })

  it('knows which types have subdomains or addresses', () => {
    expect(isNameType('domain')).toBe(true)
    expect(isNameType('subdomain')).toBe(true)
    expect(isNameType('ip-address')).toBe(false)
    expect(isAddressType('ip-address')).toBe(true)
  })

  it('explains why nothing is listed for pending, rejected and other identifiers', () => {
    expect(notScannedReason({ type: 'domain', status: 'Pending' })).toMatch(
      /waiting for verification/,
    )
    expect(notScannedReason({ type: 'domain', status: 'Rejected' })).toMatch(/not approved/)
    expect(notScannedReason({ type: 'keyword', status: 'Verified' })).toMatch(
      /monitors this identifier/,
    )
    expect(notScannedReason({ type: 'domain', status: 'Verified' })).toBeUndefined()
  })

  it('shows monitoring status and since when in plain words', () => {
    expect(monitorStatus('Verified')).toBe('Active')
    expect(monitorStatus('Pending')).toBe('Pending')
    expect(monitorStatus('Rejected')).toBe('Rejected')
    const item = { submittedAt: '2025-06-10T05:00:00Z', reviewedAt: '2025-06-11T05:00:00Z' }
    expect(monitorSince({ ...item, status: 'Verified' })).toBe(item.reviewedAt)
    expect(monitorSince({ ...item, status: 'Pending' })).toBe(item.submittedAt)
    expect(formatDay('2025-06-10T20:00:00Z')).toBe('11 Jun 2025') // India time
    expect(formatDay(undefined)).toBe('—')
  })
})
