import { describe, expect, it } from 'vitest'
import { alertPhrase, statusAt } from './spider-status'
import type { SpiderRound } from './spider-round'

const none = { critical: 0, high: 0, medium: 0, low: 0, total: 0 }
const target = (label: string, alerts = none) => ({
  label,
  alerts,
  at: { x: 0, y: 0 },
  box: { x: 0, y: 0, width: 1, height: 1 },
  color: 'red',
  dwell: 1,
})
const round: SpiderRound = {
  d: 'M0,0',
  keyPoints: '0;1',
  keyTimes: '0;1',
  seconds: 100,
  spinning: [
    { start: 0, end: 0.2 },
    { start: 0.7, end: 0.9 },
  ],
  checks: [
    { start: 0.3, end: 0.35 },
    { start: 0.5, end: 0.55 },
  ],
}
const targets = [
  target('cms.bank.in', { ...none, critical: 3, high: 1, total: 4 }),
  target('www.bank.in'),
]

describe('spider status line', () => {
  it('says which asset is being checked and its most severe alerts', () => {
    const status = statusAt(round, targets, 0.32, 'Bank')
    expect(status).toMatchObject({
      kind: 'checking',
      text: 'Checking cms.bank.in · 3 critical alerts',
    })
    expect(status.target?.label).toBe('cms.bank.in')
    expect(statusAt(round, targets, 0.52, 'Bank').text).toBe(
      'Checking www.bank.in · no open alerts',
    )
  })

  it('says when it spins the webs or walks to the next asset', () => {
    expect(statusAt(round, targets, 0.1, 'Bank').text).toBe('Spinning the web around Bank')
    expect(statusAt(round, targets, 0.8, 'Bank').text).toBe('Strengthening the outer webs')
    expect(statusAt(round, targets, 0.4, 'Bank')).toMatchObject({
      kind: 'patrolling',
      text: 'On the way to www.bank.in',
    })
    expect(statusAt(round, targets, 0.95, 'Bank').text).toBe('Patrolling the web')
  })

  it('phrases alerts in the singular or plural', () => {
    expect(alertPhrase({ ...none, high: 1, total: 1 })).toBe('1 high alert')
    expect(alertPhrase({ ...none, low: 1200, total: 1200 })).toBe('1,200 low alerts')
  })
})
