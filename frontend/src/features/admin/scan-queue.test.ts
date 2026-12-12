import { describe, expect, it } from 'vitest'
import type { ScanningStatus } from './api'
import { ESCALATE_AFTER_MINUTES, STALLED_AFTER_MINUTES, queueState } from './scan-queue'

const now = new Date('2026-12-12T06:00:00Z')
const minutesAgo = (minutes: number) => new Date(now.getTime() - minutes * 60_000).toISOString()
const status = (overrides: Partial<ScanningStatus>): ScanningStatus => ({
  enabled: true,
  dailyManualLimit: 10,
  queued: 0,
  running: 0,
  oldestWaitingSince: null,
  ...overrides,
})

describe('queueState', () => {
  it('treats scans waiting behind running ones as normal', () => {
    const state = queueState(
      status({ running: 2, queued: 4, oldestWaitingSince: minutesAgo(30) }),
      now,
    )
    expect(state.tone).toBe('running')
    expect(state.label).toBe('2 running · 4 waiting')
    expect(state.message).toContain('waiting in line')
    expect(state.message).toContain('Nothing to do')
  })

  it('says nothing is waiting when the line is empty', () => {
    expect(queueState(status({}), now).tone).toBe('idle')
  })

  it('waits a few minutes before calling waiting scans a problem', () => {
    const fresh = queueState(status({ queued: 3, oldestWaitingSince: minutesAgo(1) }), now)
    expect(fresh.tone).toBe('starting')

    const late = queueState(
      status({ queued: 3, oldestWaitingSince: minutesAgo(STALLED_AFTER_MINUTES) }),
      now,
    )
    expect(late.tone).toBe('stalled')
    expect(late.waitedMinutes).toBe(STALLED_AFTER_MINUTES)
    expect(late.message).toContain('restarting')
  })

  it('asks for a restart only after a long wait, without technical commands', () => {
    const state = queueState(
      status({ queued: 1, oldestWaitingSince: minutesAgo(ESCALATE_AFTER_MINUTES + 5) }),
      now,
    )
    expect(state.message).toContain('Ask the technical team to restart')
    expect(state.message).not.toMatch(/dotnet|Worker|log/i)
  })

  it('shows when scanning is switched off', () => {
    expect(queueState(status({ enabled: false, queued: 2 }), now).tone).toBe('paused')
  })
})
