import { describe, expect, it } from 'vitest'
import type { ModuleSettings } from './settings-api'
import {
  allowedStatuses,
  deviceLabel,
  limitError,
  moduleChanged,
  moveItem,
  SCANNING_LIMITS,
} from './settings-form'

describe('limitError', () => {
  it('accepts whole numbers inside the limits only', () => {
    const limit = SCANNING_LIMITS.parallelScans
    expect(limitError('1', limit)).toBeNull()
    expect(limitError('8', limit)).toBeNull()
    expect(limitError('9', limit)).toContain('1 to 8')
    expect(limitError('0', limit)).not.toBeNull()
    expect(limitError('', limit)).not.toBeNull()
    expect(limitError('2.5', limit)).not.toBeNull()
    expect(limitError('1e1', { min: 1, max: 100 })).not.toBeNull()
  })
})

describe('moveItem', () => {
  it('moves one place and stops at the ends', () => {
    expect(moveItem(['a', 'b', 'c'], 2, -1)).toEqual(['a', 'c', 'b'])
    expect(moveItem(['a', 'b', 'c'], 0, -1)).toEqual(['a', 'b', 'c'])
    expect(moveItem(['a', 'b', 'c'], 2, 1)).toEqual(['a', 'b', 'c'])
  })
})

describe('deviceLabel', () => {
  it('tells browsers apart that imitate each other', () => {
    const chrome =
      'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/143.0.0.0 Safari/537.36'
    expect(deviceLabel(chrome)).toBe('Chrome on Windows')
    expect(deviceLabel(`${chrome} Edg/143.0.0.0`)).toBe('Edge on Windows')
    expect(deviceLabel('Mozilla/5.0 (Linux; Android 16) Chrome/143.0 Safari/537.36')).toBe(
      'Chrome on Android',
    )
    expect(deviceLabel(undefined)).toBe('Unknown device')
    expect(deviceLabel('curl/8')).toBe('Unknown device')
  })
})

describe('allowedStatuses', () => {
  it('offers Active and Beta only when a scanner exists', () => {
    expect(allowedStatuses(true, 'Active')).toEqual(['Active', 'Beta', 'ComingSoon', 'Hidden'])
    expect(allowedStatuses(false, 'ComingSoon')).toEqual(['ComingSoon', 'Hidden'])
  })

  it('keeps the current status selectable', () => {
    expect(allowedStatuses(false, 'Active')).toEqual(['Active', 'ComingSoon', 'Hidden'])
  })
})

describe('moduleChanged', () => {
  const saved: ModuleSettings = {
    code: 'reputrac',
    name: 'RepuTrac',
    iconKey: 'reputrac',
    status: 'Active',
    hasScanner: true,
    subModules: [
      { code: 'ip-reputation', name: 'IP Reputation', status: 'Active', hasScanner: true },
      { code: 'domain-reputation', name: 'Domain Reputation', status: 'Active', hasScanner: true },
    ],
  }

  it('notices names, status and page order, but not spaces around a name', () => {
    expect(moduleChanged(saved, { ...saved, name: ' RepuTrac ' })).toBe(false)
    expect(moduleChanged(saved, { ...saved, status: 'Beta' })).toBe(true)
    expect(moduleChanged(saved, { ...saved, subModules: [...saved.subModules].reverse() })).toBe(
      true,
    )
  })
})
