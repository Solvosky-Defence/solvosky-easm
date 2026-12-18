import { render, screen, waitFor } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { moduleView, moduleViews } from './view-specs'
import { CountryFlag } from './CountryFlag'
import { ScoreGauge } from './cells'

describe('CountryFlag', () => {
  it('shows the flag as a bundled image with the country name as its tooltip', async () => {
    const { container } = render(<CountryFlag code="in" name="India" />)

    const flag = screen.getByRole('img', { name: 'India' })
    expect(flag.textContent).toContain('India') // the hover tooltip
    await waitFor(() =>
      expect(container.querySelector('img')?.getAttribute('src')).toMatch(/^data:image\/svg\+xml/),
    )
  })

  it('shows a dash without a country code', () => {
    render(<CountryFlag code="" />)
    expect(screen.getByText('—')).toBeTruthy()
  })
})

describe('Domain Impersonation table', () => {
  it('has AI Score, IP address and the Location flag, and no charts', () => {
    const view = moduleViews['brandguard/domain-impersonation']!
    expect(view.charts).toEqual([])
    expect(view.table.columns.map((c) => c.header)).toEqual([
      'Alert ID',
      'Domain',
      'IP address',
      'AI Score',
      'MX',
      'Site',
      'Location',
      'Severity',
      'Status',
      'Detection date',
      'Actions',
    ])
    expect(view.table.columns.find((c) => c.key === 'location')?.look).toBe('flag')
  })
})

describe('AI Score gauge', () => {
  it('shows the score in a ring with its match level', () => {
    render(<ScoreGauge value={94} />)

    const gauge = screen.getByRole('img', { name: 'AI Score 94% · Critical match' })
    expect(gauge.textContent).toContain('94')
    expect(gauge.textContent).not.toContain('Critical match\n') // no words beside the ring, only in the tooltip
  })

  it.each([
    [82, 'High'],
    [60, 'Medium'],
    [30, 'Low'],
  ])('labels %i as %s', (value, level) => {
    render(<ScoreGauge value={value} />)
    expect(screen.getByRole('img', { name: `AI Score ${value}% · ${level} match` })).toBeTruthy()
  })
})

describe('WHOIS Discovery columns', () => {
  it('has no Severity or Status columns and shows Location as a flag', () => {
    const view = moduleView('assetscope', 'whois-watchguard', undefined)
    const keys = view.table.columns.map((c) => c.key)
    expect(keys).not.toContain('severity')
    expect(keys).not.toContain('status')
    expect(keys).toContain('detected')
    expect(view.table.columns.find((c) => c.key === 'location')?.look).toBe('flag')
  })
})
