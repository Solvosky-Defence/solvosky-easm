import type { ScanningStatus } from './api'

/** How the scan line looks right now (Scans page header). */
export type QueueTone = 'paused' | 'idle' | 'running' | 'starting' | 'stalled'

export interface QueueState {
  tone: QueueTone
  /** Short label on the header chip. */
  label: string
  title: string
  message: string
  /** Minutes the longest-waiting scan has waited (only while scans wait). */
  waitedMinutes?: number
}

/**
 * Waiting this long with nothing running means scans are not being started. Shorter waits are normal: a scan
 * starts within a minute, and a restart or deploy of the service pauses scanning for a few minutes.
 */
export const STALLED_AFTER_MINUTES = 5

/** After this long the admin should ask for the scanning service to be restarted. */
export const ESCALATE_AFTER_MINUTES = 15

const plural = (count: number, one: string, many = `${one}s`) =>
  `${count} ${count === 1 ? one : many}`

/** The scan line's state in plain words, for the Super Admin and the team (no technical terms). */
export function queueState(status: ScanningStatus, now: Date = new Date()): QueueState {
  const { running, queued } = status
  const since = status.oldestWaitingSince ? new Date(status.oldestWaitingSince) : null
  const waitedMinutes =
    since && !Number.isNaN(since.getTime())
      ? Math.max(0, Math.floor((now.getTime() - since.getTime()) / 60_000))
      : undefined

  if (!status.enabled) {
    return {
      tone: 'paused',
      label: 'Scanning off',
      title: 'Scanning is switched off',
      message:
        'No scan starts while scanning is switched off; waiting scans are skipped. Switch scanning on to start again.',
    }
  }

  if (running > 0) {
    return {
      tone: 'running',
      label: queued > 0 ? `${running} running · ${queued} waiting` : `${running} running`,
      title: 'Scans are running',
      message:
        queued > 0
          ? `Scans run a few at a time, one after another, so customer sites are never overloaded. ${plural(running, 'scan')} running now and ${plural(queued, 'scan')} waiting in line – each one starts automatically when a running scan finishes. Nothing to do.`
          : `${plural(running, 'scan')} running now. Results appear in the module pages as soon as each scan finishes.`,
      waitedMinutes: queued > 0 ? waitedMinutes : undefined,
    }
  }

  if (queued === 0) {
    return {
      tone: 'idle',
      label: 'No scans waiting',
      title: 'All scans are done',
      message:
        'Nothing is running or waiting. A new scan starts within a minute of being requested.',
    }
  }

  if (waitedMinutes === undefined || waitedMinutes < STALLED_AFTER_MINUTES) {
    return {
      tone: 'starting',
      label: `${queued} starting`,
      title: 'Scans are about to start',
      message: `${plural(queued, 'scan')} will start within a minute or two. Nothing to do.`,
      waitedMinutes,
    }
  }

  return {
    tone: 'stalled',
    label: `${queued} waiting`,
    title: 'Scans are not starting',
    message:
      waitedMinutes >= ESCALATE_AFTER_MINUTES
        ? `${plural(queued, 'scan')} have waited ${plural(waitedMinutes, 'minute')} and none is running. Ask the technical team to restart the scanning service; waiting scans then start on their own – nobody needs to request them again.`
        : `${plural(queued, 'scan')} have waited ${plural(waitedMinutes, 'minute')} and none is running. The scanning service is probably restarting after an update; waiting scans start on their own when it is back. If this lasts more than ${ESCALATE_AFTER_MINUTES} minutes, ask the technical team to restart it.`,
    waitedMinutes,
  }
}
