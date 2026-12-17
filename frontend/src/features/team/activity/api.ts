import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { apiClient } from '../../../lib/api/client'
import { teamKeys } from '../../workspace/team-api'

/** One line of the organisation's activity log (GET /team/activity). All values are plain text. */
export interface ActivityEntry {
  id: string
  occurredAt: string
  action: string
  category: string
  summary: string
  actorId?: string | null
  actorName: string
  /** "Org Admin", "Analyst", "SolvoSky support" or "System". */
  actorRole: string
  targetType?: string | null
  ipAddress?: string | null
}

export interface ActivityActor {
  id: string
  name: string
  role: string
}

export interface ActivityOptions {
  actors: ActivityActor[]
  categories: string[]
  resources: string[]
}

export type ActivityScope = 'admins' | 'users'

/** Query of the log: paging, search and filters; `actor` holds user IDs (sent as repeated parameters). */
export interface ActivityParams {
  /** Audit Log → Admin Activity (Org Admins, SolvoSky support, system) or User Activity (Analysts). */
  scope?: ActivityScope
  page: number
  pageSize: number
  search?: string
  actor: string[]
  category?: string
  resource?: string
  from?: string
  to?: string
}

export const ACTIVITY_EXPORT_URL = '/team/activity/export'

export const activityKeys = {
  list: (params: ActivityParams) => [...teamKeys.all, 'activity', params] as const,
  options: () => [...teamKeys.all, 'activity', 'options'] as const,
}

/** Empty values left out; lists repeated (actor=a&actor=b), the form the API binds to an array. */
export function activityQuery(params: Partial<ActivityParams>): URLSearchParams {
  const query = new URLSearchParams()
  for (const [key, value] of Object.entries(params)) {
    if (Array.isArray(value)) value.forEach((v) => query.append(key, v))
    else if (value !== undefined && value !== '') query.set(key, String(value))
  }
  return query
}

export const useActivity = (params: ActivityParams) =>
  useQuery({
    queryKey: activityKeys.list(params),
    queryFn: async ({ signal }) =>
      (
        await apiClient.get<{ items: ActivityEntry[]; totalCount: number }>('/team/activity', {
          params: activityQuery(params),
          signal,
        })
      ).data,
    placeholderData: keepPreviousData,
  })

export const useActivityOptions = () =>
  useQuery({
    queryKey: activityKeys.options(),
    queryFn: async ({ signal }) =>
      (await apiClient.get<ActivityOptions>('/team/activity/options', { signal })).data,
    staleTime: 60_000,
  })

/** One click: the page and the visible label of the control (never what was typed). */
export interface ClickRecord {
  path: string
  title: string
  label: string
}

/** Sends a batch of clicks (Audit Log). Failures are ignored on purpose: tracking never disturbs the page. */
export async function recordClicks(clicks: ClickRecord[]): Promise<void> {
  if (clicks.length === 0) return
  try {
    await apiClient.post('/activity/clicks', { clicks })
  } catch {
    // Offline, signed out or outside a workspace: these clicks are simply not recorded.
  }
}

/** Records the workspace page the user opened (Audit Log). Failures are ignored on purpose. */
export async function recordPageView(path: string, title: string): Promise<void> {
  try {
    await apiClient.post('/activity/page-views', { path, title })
  } catch {
    // Tracking must never disturb the page (offline, Super Admin outside a workspace …).
  }
}
