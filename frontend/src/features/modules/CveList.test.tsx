import { cleanup, render, screen } from '@testing-library/react'
import { afterEach, describe, expect, it } from 'vitest'
import { CveList, cveIds } from './CveList'
import { readChecks, tableHeaders } from './EvidenceDetails'

afterEach(cleanup)

describe('CVE ID column', () => {
  it('keeps only well-formed CVE numbers, each once', () => {
    expect(
      cveIds([
        'CVE-2020-11022',
        'CVE-2020-11022',
        'GHSA-xxxx',
        'javascript:alert(1)',
        7,
        'CVE-2019-11358',
      ]),
    ).toEqual(['CVE-2020-11022', 'CVE-2019-11358'])
    expect(cveIds(null)).toEqual([])
  })

  it('links each CVE to its NVD page in a new tab', () => {
    render(<CveList ids={['CVE-2026-27212']} />)
    const link = screen.getByRole('link', { name: /CVE-2026-27212/ })
    expect(link.getAttribute('href')).toBe('https://nvd.nist.gov/vuln/detail/CVE-2026-27212')
    expect(link.getAttribute('rel')).toContain('noopener')
  })

  it('shows a dash when a check names no CVE', () => {
    render(<CveList ids={[]} />)
    expect(screen.getByText('—')).toBeTruthy()
  })

  it('reads the CVEs of a card and shows the column only when there are some', () => {
    const [check] = readChecks({
      checks: [{ name: 'Swiper 8.4.5', status: 'Vulnerable', cves: ['CVE-2026-27212'] }],
    })
    expect(check?.cves).toEqual(['CVE-2026-27212'])
    expect(readChecks({ checks: [{ name: 'SPF', status: 'Pass' }] })[0]?.cves).toEqual([])

    expect(tableHeaders(true, true)).toEqual([
      'Check',
      'Result',
      'CVE ID',
      'What was found',
      'Evidence',
      'Recommendation',
    ])
    expect(tableHeaders(false, false)).toEqual([
      'Check',
      'Result',
      'What was found',
      'Recommendation',
    ])
  })

  it('adds the Impact column only when the finding has one (Header Health)', () => {
    expect(tableHeaders(false, false, true)).toEqual([
      'Check',
      'Result',
      'What was found',
      'Impact',
      'Recommendation',
    ])
  })
})
