import { describe, expect, it } from 'vitest'
import { protocolRows, readDkim } from './EmailAuthDetails'
import type { MailCheck } from './EvidenceDetails'

const check = (name: string, lines: string[] = []): MailCheck => ({
  name,
  status: 'Key published',
  tone: 'good',
  lines,
  records: [],
  recommendation: '',
  cves: [],
})

describe('EmailAuthDetails', () => {
  it('orders the rows SPF, DMARC, DKIM', () => {
    const rows = protocolRows([check('DKIM'), check('Other'), check('SPF'), check('DMARC')])
    expect(rows.map((r) => r.name)).toEqual(['SPF', 'DMARC', 'DKIM'])
  })

  it('reads DKIM selectors, algorithm and key size', () => {
    const dkim = readDkim(
      check('DKIM', [
        's1._domainkey → s1.domainkey.u123.wl.sendgrid.net · Key published · RSA 2048',
        's2._domainkey → (published here) · Key published · RSA 2048',
      ]),
    )
    expect(dkim).toEqual({ selectors: ['s1', 's2'], algorithm: 'RSA', keySize: '2048-bit' })
  })

  it('has no DKIM details when no key was found', () => {
    expect(readDkim(check('DKIM', ['No key at the 40 common selectors checked.']))).toEqual({
      selectors: [],
      algorithm: null,
      keySize: null,
    })
  })
})

describe('Mail Security rows', () => {
  it('orders MX, STARTTLS, MTA-STS, TLS-RPT', async () => {
    const { TRANSPORT_PROTOCOLS } = await import('./EmailAuthDetails')
    const rows = protocolRows(
      [check('TLS-RPT'), check('MX'), check('MTA-STS'), check('STARTTLS'), check('SPF')],
      TRANSPORT_PROTOCOLS,
    )
    expect(rows.map((r) => r.name)).toEqual(['MX', 'STARTTLS', 'MTA-STS', 'TLS-RPT'])
  })
})
