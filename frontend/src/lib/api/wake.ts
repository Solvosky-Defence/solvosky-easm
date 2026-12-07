import { apiClient } from './client'

/**
 * Starts the API if it was asleep: the free hosting plan stops it after 15 minutes without visitors, and starting
 * again takes up to about a minute. Called when a sign-in page opens, so the server is usually ready by the time the
 * person submits. The result is ignored; a failure here never shows an error.
 */
export function wakeServer(): void {
  apiClient.get('/system/info', { skipAuthRefresh: true }).catch(() => undefined)
}
