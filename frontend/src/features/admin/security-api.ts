import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { apiClient } from '../../lib/api/client'
import { adminKeys } from './api'
import type { UserStatus } from './api'
import type { Identity } from './IdentityDialog'

// Providers & e-mail and Super Admins (backend: AdminIntegrationsController, AdminSuperAdminsController).

export interface Provider {
  code: string
  name: string
  usedFor: string
  /** Name of the server setting that holds the key; the key itself never leaves the server. */
  setting: string
  configured: boolean
}

export interface Integrations {
  providers: Provider[]
  email: { enabled: boolean; transport: string; fromAddress: string }
}

export interface TestResult {
  ok: boolean
  message: string
}

export interface SuperAdminSession {
  id: string
  startedAt: string
  lastSeenAt: string
  ipAddress?: string
  userAgent?: string
  isCurrent: boolean
}

export interface SuperAdmin {
  id: string
  name: string
  email: string
  status: UserStatus
  hasMfa: boolean
  lastSignInAt?: string
  isYou: boolean
  sessions: SuperAdminSession[]
}

export interface SuperAdminInvitation {
  userId: string
  email: string
  temporaryPassword: string
  expiresAt: string
}

const integrationsUrl = '/admin/settings/integrations'
const accountsUrl = '/admin/super-admins'
const keys = {
  integrations: [...adminKeys.all, 'settings', 'integrations'] as const,
  superAdmins: [...adminKeys.all, 'super-admins'] as const,
}

export const useIntegrations = () =>
  useQuery({
    queryKey: keys.integrations,
    queryFn: async ({ signal }) =>
      (await apiClient.get<Integrations>(integrationsUrl, { signal })).data,
    staleTime: 60_000,
  })

export const useTestProvider = () =>
  useMutation({
    mutationFn: async (code: string) =>
      (await apiClient.post<TestResult>(`${integrationsUrl}/${encodeURIComponent(code)}/test`))
        .data,
  })

export const useSendTestEmail = () =>
  useMutation({
    mutationFn: async () =>
      (await apiClient.post<TestResult>(`${integrationsUrl}/test-email`)).data,
  })

export const useSuperAdmins = () =>
  useQuery({
    queryKey: keys.superAdmins,
    queryFn: async ({ signal }) =>
      (await apiClient.get<SuperAdmin[]>(accountsUrl, { signal })).data,
    staleTime: 10_000,
  })

function useAccountAction<TInput, TResult>(action: (input: TInput) => Promise<TResult>) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: action,
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: keys.superAdmins })
      void queryClient.invalidateQueries({ queryKey: [...adminKeys.all, 'activity'] })
    },
  })
}

export const useAddSuperAdmin = () =>
  useAccountAction(
    async (input: { name: string; email: string } & Identity) =>
      (await apiClient.post<SuperAdminInvitation>(accountsUrl, input)).data,
  )

export const useReissuePassword = () =>
  useAccountAction(
    async ({ id, ...identity }: { id: string } & Identity) =>
      (
        await apiClient.post<SuperAdminInvitation>(
          `${accountsUrl}/${id}/temporary-password`,
          identity,
        )
      ).data,
  )

export const useSetSuperAdminDisabled = () =>
  useAccountAction(
    async ({ id, disable, ...identity }: { id: string; disable: boolean } & Identity) => {
      await apiClient.post(`${accountsUrl}/${id}/${disable ? 'disable' : 'reactivate'}`, identity)
    },
  )

export const useEndSession = () =>
  useAccountAction(async ({ id, sessionId }: { id: string; sessionId: string }) => {
    await apiClient.delete(`${accountsUrl}/${id}/sessions/${sessionId}`)
  })
