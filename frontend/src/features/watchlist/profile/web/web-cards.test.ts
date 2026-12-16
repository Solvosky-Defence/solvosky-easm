import { describe, expect, it } from 'vitest'
import type { WebSecurity } from '../api'
import { gradeMeter, statusText, webCards } from './web-cards'

const web: WebSecurity = {
  certificate: {
    state: 'Valid',
    issuer: "Let's Encrypt",
    expiresAt: '2027-02-25T00:00:00Z',
    daysRemaining: 71,
    protection: 'Protected',
  },
  firewall: { state: 'Detected', vendor: 'Cloudflare', blocking: 'Blocking' },
  headers: { checked: true, grade: 'B', missing: ['Content-Security-Policy'], weak: [] },
  https: { state: 'Enabled', httpsStatus: 200, redirect: true },
  availability: {
    state: 'Reachable',
    httpStatus: 301,
    httpsStatus: 200,
    checkedAt: '2026-12-16T05:00:00Z',
  },
  admin: { total: 2, open: 1, portals: ['Jenkins', 'phpMyAdmin'] },
}

const byKey = (data: WebSecurity) => Object.fromEntries(webCards(data).map((c) => [c.key, c]))

describe('Web Security cards', () => {
  it('builds six cards with the status, colour and facts of each check', () => {
    const cards = byKey(web)
    expect(Object.keys(cards)).toEqual([
      'certificate',
      'firewall',
      'headers',
      'https',
      'availability',
      'admin',
    ])
    expect(cards.certificate).toMatchObject({ status: 'Valid', tone: 'good' })
    expect(cards.certificate!.meter).toBeCloseTo((71 / 90) * 100)
    expect(cards.firewall!.facts[0]).toEqual({ label: 'Provider', value: 'Cloudflare' })
    expect(cards.headers).toMatchObject({ status: 'Grade B', tone: 'bad', meter: 75 })
    expect(cards.headers!.facts.at(-1)).toEqual({
      label: 'Add first',
      value: 'Content-Security-Policy',
    })
    expect(cards.availability!.facts[0]!.value).toBe('200 OK')
    expect(cards.admin).toMatchObject({ status: '2 Detected', tone: 'bad' })
  })

  it('warns when a firewall does not block and when HTTP is not redirected', () => {
    const cards = byKey({
      ...web,
      firewall: { state: 'Detected', vendor: 'Akamai', blocking: 'Not blocking' },
      https: { state: 'Enabled', httpsStatus: 200, redirect: false },
    })
    expect(cards.firewall!.tone).toBe('warn')
    expect(cards.https!.tone).toBe('warn')
  })

  it('stays grey and shows dashes for checks that have not run', () => {
    const cards = byKey({
      certificate: {
        state: 'Not checked',
        issuer: null,
        expiresAt: null,
        daysRemaining: null,
        protection: null,
      },
      firewall: { state: 'Not checked', vendor: null, blocking: null },
      headers: { checked: false, grade: null, missing: [], weak: [] },
      https: { state: 'Not checked', httpsStatus: null, redirect: null },
      availability: { state: 'Not checked', httpStatus: null, httpsStatus: null, checkedAt: null },
      admin: { total: 0, open: 0, portals: [] },
    })
    for (const key of ['certificate', 'firewall', 'headers', 'https', 'availability']) {
      expect(cards[key]!.tone).toBe('muted')
      expect(cards[key]!.meter).toBeUndefined()
    }
    expect(cards.admin).toMatchObject({ status: 'None found', tone: 'good' })
  })

  it('names status codes and grades', () => {
    expect(statusText(503)).toBe('503 Unavailable')
    expect(statusText(418)).toBe('418')
    expect(statusText(null)).toBe('—')
    expect(gradeMeter('a+')).toBe(100)
    expect(gradeMeter(null)).toBeUndefined()
  })
})
