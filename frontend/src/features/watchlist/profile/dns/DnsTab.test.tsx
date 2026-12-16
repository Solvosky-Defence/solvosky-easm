import { act, cleanup, fireEvent, render, screen } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { AssetProfile } from '../api'
import { DnsTab } from '../DnsTab'

const profile = {
  dns: { a: [], aaaa: [], cname: [], ns: [] },
  dnsRecords: {
    checkedAt: '2026-12-16T05:00:00Z',
    records: [
      { type: 'A', name: '@', value: '203.0.113.10', ttl: 3600 },
      { type: 'A', name: 'www', value: '203.0.113.10', ttl: 3600 },
      { type: 'MX', name: '@', value: '10 mail.bank.in', ttl: 300 },
      { type: 'NS', name: '@', value: 'ns1.bank.in', ttl: 86400 },
    ],
  },
} as unknown as AssetProfile

describe('DnsTab', () => {
  afterEach(() => {
    cleanup()
    vi.unstubAllGlobals()
  })

  it('shows the totals and every record with its host and TTL', () => {
    render(<DnsTab profile={profile} />)
    const cards = screen.getByText('Total Records').parentElement!
    expect(cards.textContent).toContain('4')
    expect(screen.getByText('IP Records').parentElement!.textContent).toContain('2')
    expect(screen.getAllByRole('row')).toHaveLength(5) // header and four records
    expect(screen.getByText('10 mail.bank.in')).toBeTruthy()
    expect(screen.getByText('86400')).toBeTruthy()
    expect(screen.getByText(/^Records collected/)).toBeTruthy()
  })

  it('filters by record type and says when a type has none', () => {
    render(<DnsTab profile={profile} />)
    fireEvent.click(screen.getByRole('button', { name: /^MX/ }))
    expect(screen.getAllByRole('row')).toHaveLength(2)

    fireEvent.click(screen.getByRole('button', { name: 'TXT' }))
    expect(screen.getByText('No TXT records')).toBeTruthy()

    fireEvent.click(screen.getByRole('button', { name: 'All Records' }))
    expect(screen.getAllByRole('row')).toHaveLength(5)
  })

  it('copies a record as a zone-file line', async () => {
    const writeText = vi.fn().mockResolvedValue(undefined)
    vi.stubGlobal('navigator', { clipboard: { writeText } })
    render(<DnsTab profile={profile} />)

    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Copy MX record 10 mail.bank.in' }))
    })
    expect(writeText).toHaveBeenCalledWith('@ 300 IN MX 10 mail.bank.in')
    expect(screen.getByRole('button', { name: 'Copied' })).toBeTruthy()
  })

  it('tells the user when only the basic records are known yet', () => {
    const basic = {
      dns: { a: ['203.0.113.10'], aaaa: [], cname: [], ns: [] },
    } as unknown as AssetProfile
    render(<DnsTab profile={basic} />)
    expect(screen.getByText(/appear after the next scan/)).toBeTruthy()
    expect(screen.getByText('—')).toBeTruthy() // no TTL yet
  })
})
