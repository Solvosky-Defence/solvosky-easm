import { describe, expect, it } from 'vitest'
import { readOpenPortDetail } from './OpenPortDetails'

describe('Open Ports details', () => {
  it('reads the detail, dropping malformed values', () => {
    const detail = readOpenPortDetail({
      detail: {
        ip: '203.0.113.10',
        port: 3306,
        service: 'MySQL',
        protocol: 'TCP',
        identified: 'Verified',
        banner: 'MySQL 8.0.36',
        risk: 'Critical',
        hosts: ['a.example.com', 'b.example.com', 'a.example.com', 42, ''],
        totalHosts: 3,
        openPorts: [
          { port: 22, service: 'SSH', risk: 'Medium' },
          { port: 3306, service: 'MySQL', risk: 'Critical' },
          { port: 99999, service: 'bad' },
          'not an object',
        ],
      },
    })
    expect(detail).toMatchObject({
      ip: '203.0.113.10',
      port: 3306,
      risk: 'Critical',
      totalHosts: 3,
    })
    expect(detail?.hosts).toEqual(['a.example.com', 'b.example.com'])
    expect(detail?.openPorts.map((o) => o.port)).toEqual([22, 3306])
  })

  it('returns null without an address or a valid port, and never trusts an unknown risk', () => {
    expect(readOpenPortDetail(null)).toBeNull()
    expect(readOpenPortDetail({ detail: { ip: '203.0.113.10', port: 0 } })).toBeNull()
    expect(
      readOpenPortDetail({ detail: { ip: '203.0.113.10', port: 80, risk: '<b>x</b>' } })?.risk,
    ).toBe('Medium')
  })
})
