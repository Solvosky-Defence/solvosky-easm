import { describe, expect, it } from 'vitest'
import { readMisconfigDetail } from './AppMisconfigDetails'

describe('App Misconfiguration details', () => {
  it('reads the stored details', () => {
    const detail = readMisconfigDetail({
      detail: {
        category: 'Security Headers',
        url: 'https://example.com/',
        owasp: 'A04:2025 – Cryptographic Failures',
        current: 'Strict-Transport-Security header missing',
        impact: 'Potential HTTPS downgrade.',
        recommendation: 'Enable HSTS.',
        evidence: ['Strict-Transport-Security: Absent', 42],
        reference: 'https://cheatsheetseries.owasp.org/x.html',
      },
    })
    expect(detail?.url).toBe('https://example.com/')
    expect(detail?.owasp).toContain('A04:2025')
    expect(detail?.evidence).toEqual(['Strict-Transport-Security: Absent'])
  })

  it('returns nothing for evidence without details', () => {
    expect(readMisconfigDetail(null)).toBeNull()
    expect(readMisconfigDetail({ summary: 'x' })).toBeNull()
    expect(readMisconfigDetail({ detail: 'text' })).toBeNull()
  })
})
