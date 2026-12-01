import { cleanup, render } from '@testing-library/react'
import { afterEach, describe, expect, it } from 'vitest'
import { LineChart } from '../../components/charts/Charts'
import { moduleRisk } from './risk'
import { buildSampleRows } from './sample-data'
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

  it('is empty when nothing is open or only info is open', () => {
    expect(moduleRisk([])).toBeUndefined()
    expect(moduleRisk([row('critical', 'Fixed'), row('high', 'False Positive')])).toBeUndefined()
    expect(moduleRisk([row('info', 'Open')])).toBeUndefined()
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
    expect(subdomain.subKey).toBe('note')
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

  it('every layout has an actions column and its sample rows fill each sub-text field', () => {
    for (const [key, view] of Object.entries(moduleViews)) {
      expect(
        view.table.columns.some((c) => c.kind === 'actions'),
        key,
      ).toBe(true)
      const rows = buildSampleRows(view)
      for (const column of view.table.columns.filter((c) => c.subKey)) {
        expect(rows[0]![column.subKey!], `${key}.${column.subKey}`).toBeTruthy()
      }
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
