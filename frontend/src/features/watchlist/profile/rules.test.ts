import { describe, expect, it } from 'vitest'
import type { AssetHost } from './api'
import { checkName } from './module-names'
import {
  dnsStatus,
  monitoringStatus,
  scanHealth,
  tlsStatus,
  webFacts,
  websiteStatus,
} from './rules'

const NOW = Date.parse('2026-12-15T10:00:00Z')

const host = (overrides: Partial<AssetHost> = {}): AssetHost => ({
  state: 'Active',
  addresses: ['9.9.9.9'],
  cnameChain: [],
  wildcard: false,
  httpStatus: 301,
  httpsStatus: 200,
  httpsRedirect: true,
  tlsIssuer: 'DigiCert Inc',
  tlsExpiresAt: '2027-02-14T00:00:00Z',
  probedAt: '2026-12-15T08:00:00Z',
  ...overrides,
})

describe('asset profile rules', () => {
  it('describes DNS and website status in plain words', () => {
    expect(dnsStatus(host()).value).toBe('Resolving')
    expect(dnsStatus(host({ state: 'Inactive' })).value).toBe('Not resolving')
    expect(dnsStatus(null).value).toBe('Not checked yet')
    expect(websiteStatus(host()).value).toBe('Reachable')
    expect(websiteStatus(host({ httpStatus: 500, httpsStatus: null })).value).toBe('Not reachable')
    expect(websiteStatus(host({ probedAt: null })).value).toBe('Not checked yet')
  })

  it('shows the certificate as valid, expiring soon or expired', () => {
    expect(tlsStatus(host(), NOW)).toEqual({
      label: 'SSL/TLS certificate',
      value: 'Valid until 14 Feb 2027 (DigiCert Inc)',
      tone: 'good',
    })
    expect(tlsStatus(host({ tlsExpiresAt: '2026-12-20T00:00:00Z' }), NOW).tone).toBe('warn')
    expect(
      tlsStatus(host({ tlsExpiresAt: '2026-12-01T00:00:00Z', tlsIssuer: null }), NOW).value,
    ).toBe('Expired on 01 Dec 2026')
    expect(tlsStatus(null).value).toBe('Not available')
  })

  it('lists the web security facts', () => {
    const facts = webFacts(host({ server: 'nginx' }))
    expect(facts.map((f) => f.label)).toEqual([
      'SSL/TLS certificate',
      'HTTPS',
      'HTTP to HTTPS redirect',
      'Web server',
      'Page title',
    ])
    expect(facts[1]?.value).toBe('Answers (200)')
    expect(facts[2]?.value).toBe('Yes')
    expect(facts[3]?.value).toBe('nginx')
  })

  it('labels monitoring and scan health', () => {
    expect(monitoringStatus('Verified').value).toBe('Enabled')
    expect(monitoringStatus('Pending').tone).toBe('warn')
    expect(scanHealth('Succeeded').value).toBe('Successful')
    expect(scanHealth('Partial').value).toBe('Partly successful')
    expect(scanHealth(undefined).value).toBe('No scans yet')
  })

  it('names a check from the module registry and links to its page', () => {
    const modules = [
      {
        code: 'surfacewatch',
        name: 'Surface Intelligence',
        iconKey: 'x',
        routeKey: 'surface',
        status: 'Active' as const,
        displayOrder: 1,
        subModules: [
          {
            code: 'header-health',
            name: 'Header Health',
            routeKey: 'headers',
            status: 'Active' as const,
            displayOrder: 1,
          },
        ],
      },
    ]
    expect(checkName(modules, 'surfacewatch', 'header-health')).toEqual({
      label: 'Surface Intelligence › Header Health',
      to: '/app/m/surface/headers',
    })
    expect(checkName(undefined, 'x', 'y')).toEqual({ label: 'x › y' })
  })
})
