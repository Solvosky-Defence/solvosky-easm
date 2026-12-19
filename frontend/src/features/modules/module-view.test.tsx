import { cleanup, render } from '@testing-library/react'
import { afterEach, describe, expect, it } from 'vitest'
import { LineChart } from '../../components/charts/Charts'
import { moduleRisk } from './risk'
import type { ResultRow } from './types'
import { moduleView, moduleViews } from './view-specs'

const row = (severity: ResultRow['severity'], status: ResultRow['status']): ResultRow => ({
  id: `${severity}-${status}`,
  severity,
  status,
})

describe('moduleRisk', () => {
  it('is the highest severity among open results', () => {
    expect(moduleRisk([row('low', 'Open'), row('high', 'Open'), row('critical', 'Fixed')])).toBe(
      'high',
    )
    expect(moduleRisk([row('critical', 'Open')])).toBe('critical')
  })

  it('is empty when nothing is open, and Low when only low findings are open', () => {
    expect(moduleRisk([])).toBeUndefined()
    expect(moduleRisk([row('critical', 'Fixed'), row('high', 'False Positive')])).toBeUndefined()
    expect(moduleRisk([row('low', 'Open')])).toBe('low')
  })
})

describe('moduleView', () => {
  it('keeps the layout sub-text and takes labels and sortability from the API columns', () => {
    const view = moduleView('assetscope', 'subdomain-mapper', [
      { key: 'id', header: 'Alert ID', kind: 'id', isOptional: false, isSortable: true },
      { key: 'subdomain', header: 'Host', kind: 'domain', isOptional: false, isSortable: false },
      { key: 'evil', header: 'X', kind: 'html', isOptional: true, isSortable: true },
    ])
    const subdomain = view.table.columns.find((c) => c.key === 'subdomain')!
    expect(subdomain.header).toBe('Host')
    expect(subdomain.subKey).toBe('parentDomain')
    expect(subdomain.sortable).toBe(false)
    expect(view.table.columns.find((c) => c.key === 'evil')!.kind).toBe('text') // unknown kinds never render HTML
  })

  it('shows Takedown only on BrandGuard pages that can be taken down', () => {
    expect(moduleViews['brandguard/social-presence']!.table.takedown).toBe(true)
    expect(moduleViews['brandguard/domain-impersonation']!.table.takedown).toBe(true)
    expect(moduleViews['brandguard/brand-visibility']!.table.takedown).toBe(false)
    expect(moduleViews['brandguard/code-exposure']!.table.takedown).toBe(false)
    expect(moduleViews['surfacewatch/open-ports']!.table.takedown).toBeFalsy()
  })

  it('keeps the Admin Exposure path look and gives Vulnerable Libraries its cards and charts', () => {
    // Admin Exposure moved from VulnIntel to Surface Intelligence.
    const portal = moduleView('surfacewatch', 'admin-portal', [
      { key: 'path', header: 'Path', kind: 'mono', isOptional: false, isSortable: true },
    ])
    expect(portal.table.columns.find((c) => c.key === 'path')!.kind).toBe('portalPath')

    const libraries = moduleViews['vulnintel/library-scanner']!
    expect(libraries.idPrefix).toBe('VR-VL')
    expect(libraries.table.columns.map((c) => c.key)).toEqual(
      expect.arrayContaining(['domain', 'library', 'version']),
    )
    expect(libraries.charts.map((c) => c.groupBy)).toEqual(['library', 'risk'])
  })

  it('calls the host column "Asset" and keeps details out of the main tables', () => {
    const header = (key: string, column: string) =>
      moduleViews[key]!.table.columns.find((c) => c.key === column)?.header
    for (const key of [
      'assetscope/whois-watchguard',
      'surfacewatch/header-health',
      'surfacewatch/certpulse',
      'mailshield/email-spoofing',
      'mailshield/mail-security',
      'mailshield/bimi-records',
      'assetscope/tech-stack',
      'assetscope/historic-ip',
      'vulnintel/library-scanner',
      'surfacewatch/admin-portal',
      'reputrac/domain-reputation',
    ]) {
      expect(header(key, 'domain'), key).toBe('Asset')
    }
    expect(header('brandguard/domain-impersonation', 'domain')).toBe('Domain') // a look-alike, not your asset

    const keys = (key: string) => moduleViews[key]!.table.columns.map((c) => c.key)
    expect(keys('mailshield/mail-security')).not.toContain('issue')
    expect(keys('assetscope/tech-stack')).not.toContain('versionState')
    expect(keys('surfacewatch/header-health')).not.toContain('impact')
    const techDomain = moduleViews['assetscope/tech-stack']!.table.columns.find(
      (c) => c.key === 'domain',
    )!
    expect(techDomain.subKey).toBeUndefined()
  })

  it('keeps the presentation looks over the API kinds', () => {
    const ports = moduleView('surfacewatch', 'open-ports', [
      { key: 'hosts', header: 'Domain', kind: 'tags', isOptional: false, isSortable: false },
    ])
    expect(ports.table.columns.find((c) => c.key === 'hosts')!.kind).toBe('hostList')
    const subdomains = moduleView('assetscope', 'subdomain-mapper', [
      { key: 'state', header: 'State', kind: 'muted', isOptional: true, isSortable: true },
    ])
    expect(subdomains.table.columns.find((c) => c.key === 'state')!.kind).toBe('liveState')
    const location = moduleViews['assetscope/historic-ip']!.table.columns.find(
      (c) => c.key === 'location',
    )!
    expect(location.look).toBe('flag') // the change history replaces the "Previously …" line
  })

  it('every layout has an actions column', () => {
    for (const [key, view] of Object.entries(moduleViews)) {
      expect(
        view.table.columns.some((c) => c.kind === 'actions'),
        key,
      ).toBe(true)
    }
  })
})

describe('LineChart', () => {
  afterEach(() => cleanup())

  it('draws one point per value and lists all values in its title', () => {
    render(
      <LineChart
        title="Activity Timeline"
        data={[
          { name: '2026-11-27', value: 2 },
          { name: '2026-11-28', value: 5 },
          { name: '2026-11-29', value: 1 },
        ]}
      />,
    )
    expect(document.querySelectorAll('svg circle')).toHaveLength(3)
    expect(document.querySelector('svg title')!.textContent).toBe(
      'Activity Timeline: 2026-11-27 2, 2026-11-28 5, 2026-11-29 1',
    )
  })

  it('shows "No data yet" without values', () => {
    const { getByText } = render(<LineChart title="Empty" data={[]} />)
    expect(getByText('No data yet')).toBeTruthy()
  })
})
