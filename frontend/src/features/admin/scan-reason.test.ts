import { describe, expect, it } from 'vitest'
import { scanReason } from './scans'

describe('scanReason', () => {
  it('explains sites that could not be checked', () => {
    expect(scanReason('sites_not_checked_1')).toBe(
      '1 site not checked (no answer, blocked, error page or redirect to another site); earlier results kept',
    )
    expect(scanReason('sites_not_checked_3')).toBe(
      '3 sites not checked (no answer, blocked, error page or redirect to another site); earlier results kept',
    )
  })

  it('explains skipped Open Ports addresses, also when joined', () => {
    expect(scanReason('cdn_addresses_skipped_2')).toBe(
      '2 CDN addresses skipped (shared CDN edge, not your server)',
    )
    expect(scanReason('addresses_answer_all_ports_1')).toBe(
      '1 address skipped (answers on every port: firewall or proxy, not real services)',
    )
    expect(scanReason('cdn_addresses_skipped_1;addresses_answer_all_ports_3')).toBe(
      '1 CDN address skipped (shared CDN edge, not your server); 3 addresses skipped (answers on every port: firewall or proxy, not real services)',
    )
  })

  it('keeps the existing reasons', () => {
    expect(scanReason('no_verified_identifiers')).toBe(
      'No verified domain, subdomain or IP address to scan',
    )
    expect(scanReason(null)).toBe('—')
  })
})
