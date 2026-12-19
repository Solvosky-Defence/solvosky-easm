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

  it('explains scanned CDN addresses', () => {
    expect(scanReason('cdn_addresses_scanned_12')).toBe(
      '12 CDN addresses scanned (shared CDN edge servers)',
    )
  })

  it('explains IP Reputation notes', () => {
    expect(scanReason('abuseipdb_off;blocklists_unavailable_1')).toBe(
      'AbuseIPDB key not set: blocklists only; 1 reputation source did not answer (skipped this scan)',
    )
    expect(scanReason('spamhaus_off')).toBe('Spamhaus key not set: Spamhaus ZEN not checked')
    expect(scanReason('addresses_not_checked_2;abuseipdb_limit')).toBe(
      '2 addresses not checked (no reputation source answered); earlier results kept; AbuseIPDB daily limit reached: blocklists only for the rest',
    )
  })

  it('explains Domain Reputation notes', () => {
    expect(scanReason('domain_not_checked;blocklists_unavailable_2')).toBe(
      'No reputation source answered; earlier result kept; 2 reputation sources did not answer (skipped this scan)',
    )
    expect(scanReason('urlhaus_off;phishing_list_unavailable')).toBe(
      'abuse.ch key not set: URLhaus not checked; Phishing list could not be downloaded (skipped this scan)',
    )
    expect(scanReason('urlhaus_unavailable')).toBe('URLhaus did not answer (skipped this scan)')
    expect(scanReason('address_limit')).toBe(
      'Address limit per domain reached (raise AddressScanMaxHosts to check more)',
    )
  })

  it('explains library versions OSV.dev did not answer for', () => {
    expect(scanReason('sites_not_checked_2;libraries_not_checked_3')).toBe(
      '2 sites not checked (no answer, blocked, error page or redirect to another site); earlier results kept; 3 library versions not checked (OSV.dev did not answer); earlier results kept',
    )
    expect(scanReason('libraries_not_checked_1')).toBe(
      '1 library version not checked (OSV.dev did not answer); earlier results kept',
    )
  })

  it('explains a missing EPSS answer', () => {
    expect(scanReason('epss_unavailable_12')).toBe(
      '12 CVEs without a chance-of-attack score (FIRST EPSS did not answer)',
    )
    expect(scanReason('epss_unavailable_1')).toBe(
      '1 CVE without a chance-of-attack score (FIRST EPSS did not answer)',
    )
  })

  it('keeps the existing reasons', () => {
    expect(scanReason('no_verified_identifiers')).toBe(
      'No verified domain, subdomain or IP address to scan',
    )
    expect(scanReason(null)).toBe('—')
  })
})
