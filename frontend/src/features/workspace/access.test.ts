import { describe, expect, it } from 'vitest'
import { allowedItems, can, hasModule, organisationStatus, PERMISSIONS } from './access'
import type { Me } from './api'

const analyst: Me = {
  user: { id: 'u-1', displayName: 'Ana', email: 'ana@example.com', role: 'Analyst' },
  organization: {
    id: 'org-1',
    name: 'Acme',
    rootDomain: 'acme.example.com',
    plan: 'Professional',
    subscriptionStatus: 'Active',
    startsOn: '2026-01-01',
    endsOn: '2027-01-01',
    scanningEnabled: true,
  },
  modules: ['assetscope', 'surfacewatch'],
  permissions: ['findings.view', 'watchlist.view', 'audit.view'],
}

describe('workspace access helpers', () => {
  it('checks permissions and modules, denying while /me is still loading', () => {
    expect(can(analyst, PERMISSIONS.watchListView)).toBe(true)
    expect(can(analyst, PERMISSIONS.usersAnalystCreate)).toBe(false)
    expect(can(undefined, PERMISSIONS.findingsView)).toBe(false)

    expect(hasModule(analyst, 'surfacewatch')).toBe(true)
    expect(hasModule(analyst, 'mailshield')).toBe(false)
    expect(hasModule(undefined, 'assetscope')).toBe(false)
  })

  it('keeps menu items the user may open, and items without a permission', () => {
    const items = [
      { label: 'Watch List', permission: PERMISSIONS.watchListView },
      { label: 'Users', permission: PERMISSIONS.usersAnalystCreate },
      { label: 'Settings' },
    ]
    expect(allowedItems(items, analyst).map((i) => i.label)).toEqual(['Watch List', 'Settings'])
    expect(allowedItems(items, undefined).map((i) => i.label)).toEqual(['Settings'])
  })

  it('describes the organisation in the header', () => {
    expect(organisationStatus(analyst)).toBe('acme.example.com · Real-time monitoring')
    expect(
      organisationStatus({
        ...analyst,
        organization: {
          ...analyst.organization!,
          rootDomain: undefined,
          subscriptionStatus: 'Expired',
        },
      }),
    ).toBe('Subscription expired')
    expect(organisationStatus({ ...analyst, organization: undefined })).toBeUndefined()
  })
})
