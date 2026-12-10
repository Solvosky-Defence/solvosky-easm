import { useQuery } from '@tanstack/react-query'
import { apiClient } from '../../lib/api/client'
import { setDisplayTimeZone } from '../../lib/datetime'
import type { UserRole } from '../auth/api'
import type { ModuleDefinition } from '../catalog/api'

export type SubscriptionStatus = 'Trial' | 'Active' | 'Paused' | 'Expired' | 'Cancelled'

export interface MeOrganization {
  id: string
  reference?: string
  name: string
  rootDomain?: string
  plan: 'Starter' | 'Professional' | 'Enterprise'
  subscriptionStatus: SubscriptionStatus
  startsOn: string
  endsOn: string
  scanningEnabled: boolean
}

/**
 * Who is signed in and what they may use (GET /api/v1/me). The UI hides what is not allowed; the API checks
 * every request again, so this is convenience, not security (SRS FR-ROLE-05/06).
 */
export interface Me {
  user: { id: string; reference?: string; displayName: string; email: string; role: UserRole }
  organization?: MeOrganization
  modules: string[]
  permissions: string[]
  /** IANA zone times are shown in (Platform settings → General). */
  timeZone?: string
}

export type WatchListStatus = 'Pending' | 'Verified' | 'Rejected'

export interface WatchListItem {
  id: string
  type: string
  typeName: string
  value: string
  status: WatchListStatus
  submittedAt: string
  reviewedAt?: string
}

export const workspaceKeys = {
  me: ['workspace', 'me'] as const,
  modules: ['workspace', 'modules'] as const,
}

export function useMe() {
  return useQuery({
    queryKey: workspaceKeys.me,
    queryFn: async ({ signal }) => {
      const me = (await apiClient.get<Me>('/me', { signal })).data
      setDisplayTimeZone(me.timeZone)
      return me
    },
    staleTime: 60_000,
  })
}

/** Modules of the organisation's subscription (sidebar, dashboard cards). */
export function useWorkspaceModules() {
  return useQuery({
    queryKey: workspaceKeys.modules,
    queryFn: async ({ signal }) =>
      (await apiClient.get<ModuleDefinition[]>('/workspace/modules', { signal })).data,
    staleTime: 5 * 60_000,
  })
}
