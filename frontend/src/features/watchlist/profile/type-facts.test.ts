import { describe, expect, it } from 'vitest'
import { ASSET_TYPES, assetType } from './asset-types'
import { appInfo, cardNetwork, socialProfile } from './type-facts'

describe('asset type facts', () => {
  it('reads the platform and handle of social profile URLs', () => {
    expect(socialProfile('https://www.instagram.com/examplebank/')).toEqual({
      platform: 'Instagram',
      username: '@examplebank',
    })
    expect(socialProfile('https://www.linkedin.com/company/example-bank')).toEqual({
      platform: 'LinkedIn',
      username: '@example-bank',
    })
    expect(socialProfile('not a url')).toEqual({ platform: 'Unknown', username: '—' })
  })

  it('reads the store and app id of app URLs', () => {
    expect(appInfo('https://play.google.com/store/apps/details?id=com.bank.app')).toEqual({
      store: 'Google Play',
      appId: 'com.bank.app',
    })
    expect(appInfo('https://apps.apple.com/in/app/bank/id1234567')).toEqual({
      store: 'App Store',
      appId: '1234567',
    })
  })

  it('names the card network from the BIN prefix', () => {
    expect(cardNetwork('45678901')).toBe('Visa')
    expect(cardNetwork('522233')).toBe('Mastercard')
    expect(cardNetwork('222100')).toBe('Mastercard')
    expect(cardNetwork('371234')).toBe('American Express')
    expect(cardNetwork('608001')).toBe('RuPay')
    expect(cardNetwork('999999')).toBe('Unknown')
  })

  it('gives every identifier type an overview, findings and history tab', () => {
    for (const spec of Object.values(ASSET_TYPES)) {
      const kinds = spec.tabs.map((t) => t.kind)
      expect(kinds[0]).toBe('overview')
      expect(kinds).toContain('findings')
      expect(kinds).toContain('history')
      for (const tab of spec.tabs.filter((t) => t.kind === 'check')) {
        expect(tab.checks?.every((c) => /^[a-z0-9-]+\/[a-z0-9-]+$/.test(c))).toBe(true)
      }
    }
    expect(assetType('unknown-type').tabs.map((t) => t.key)).toEqual([
      'overview',
      'findings',
      'history',
    ])
  })
})
