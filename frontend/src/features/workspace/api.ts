import { useQuery } from '@tanstack/react-query'
import { apiClient } from '../../lib/api/client'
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
  lastScannedAt?: string
  /** Live subdomains found (domain and subdomain identifiers; null for other types). */
  subdomains?: number | null
  /** Public IP addresses found (1 for an IP address identifier; null for other types). */
  addresses?: number | null
  /** Open alerts on assets found under the identifier. */
  openAlerts?: { critical: number; high: number; medium: number; low: number; total: number } | null
}

export const workspaceKeys = {
  me: ['workspace', 'me'] as const,
  modules: ['workspace', 'modules'] as const,
}

export function useMe() {
  return useQuery({
    queryKey: workspaceKeys.me,
    queryFn: async ({ signal }) => (await apiClient.get<Me>('/me', { signal })).data,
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
