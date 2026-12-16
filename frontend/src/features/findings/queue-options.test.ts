import { describe, expect, it } from 'vitest'
import {
  assigneeOptions,
  moduleOptions,
  riskBand,
  STATUS_OPTIONS,
  subModuleOptions,
} from './queue-options'

const modules = [
  {
    code: 'assetscope',
    name: 'AssetScope',
    open: 3,
    subModules: [{ code: 'whois-watchguard', name: 'WHOIS WatchGuard' }],
  },
  { code: 'surfacewatch', name: 'SurfaceWatch', open: 0, subModules: [] },
]

describe('findings queue options', () => {
  it('colours risk like the severities it comes from', () => {
    expect(riskBand(100)).toBe('critical')
    expect(riskBand(73)).toBe('high')
    expect(riskBand(45)).toBe('medium')
    expect(riskBand(20)).toBe('low')
    expect(riskBand(0)).toBe('none')
  })

  it('lists modules with open counts, and sub-modules only for the chosen module', () => {
    expect(moduleOptions(modules)).toEqual([
      { value: 'assetscope', label: 'AssetScope (3)' },
      { value: 'surfacewatch', label: 'SurfaceWatch (0)' },
    ])
    expect(moduleOptions(undefined)).toEqual([])
    expect(subModuleOptions(modules, 'assetscope')).toEqual([
      { value: 'whois-watchguard', label: 'WHOIS WatchGuard' },
    ])
    expect(subModuleOptions(modules, undefined)).toEqual([])
  })

  it('offers me and nobody before the people, and readable status labels', () => {
    const options = assigneeOptions([{ id: 'u1', name: 'Asha', role: 'Analyst' }])
    expect(options).toEqual([
      { value: 'me', label: 'Assigned to me' },
      { value: 'none', label: 'Unassigned' },
      { value: 'u1', label: 'Asha' },
    ])
    expect(STATUS_OPTIONS).toContainEqual({ value: 'AcceptedRisk', label: 'Accept Risk' })
  })
})
