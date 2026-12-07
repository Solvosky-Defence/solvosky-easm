import { describe, expect, it } from 'vitest'
import { scanReason } from './scans'

describe('scanReason', () => {
  it('explains Header Health sites that could not be checked', () => {
    expect(scanReason('sites_not_checked_1')).toBe(
      '1 site not checked (blocked, error page or redirect to another site); earlier results kept',
    )
    expect(scanReason('sites_not_checked_3')).toBe(
      '3 sites not checked (blocked, error page or redirect to another site); earlier results kept',
    )
  })

  it('keeps the existing reasons', () => {
    expect(scanReason('no_verified_identifiers')).toBe(
      'No verified domain, subdomain or IP address to scan',
    )
    expect(scanReason(null)).toBe('—')
  })
})
