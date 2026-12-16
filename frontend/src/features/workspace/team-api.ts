import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { apiClient } from '../../lib/api/client'
import type { AdminUser, Invitation, ListParams } from '../admin/api'

/**
 * A member of the signed-in Org Admin's organisation (GET /api/v1/team). Same fields as the CPanel user row, plus
 * whether it is the signed-in user and whether they may manage it (Analysts only, never themselves).
 */
export interface TeamMember extends Omit<
  AdminUser,
  'reference' | 'organizationId' | 'organizationName'
> {
  isSelf: boolean
  canManage: boolean
}

export interface TeamPage {
  items: TeamMember[]
  page: number
  pageSize: number
  totalCount: number
}

const base = 'team'

/** Counter cards of the Members tab (GET /team/summary). Pending = invited, not set up yet. */
export interface TeamSummary {
  total: number
  orgAdmins: number
  analysts: number
  pending: number
  active: number
  suspended: number
}

/** A change to a user of the organisation (Activity tab). SolvoSky staff are shown as "SolvoSky support". */
export interface TeamActivity {
  id: string
  occurredAt: string
  action: string
  summary: string
  actorName: string
}

export const teamKeys = {
  all: ['team'] as const,
  list: (params: ListParams) => [...teamKeys.all, params] as const,
  summary: () => [...teamKeys.all, 'summary'] as const,
  activity: (params: ListParams) => [...teamKeys.all, 'activity', params] as const,
}

function clean(params: ListParams): ListParams {
  return Object.fromEntries(
    Object.entries(params).filter(([, v]) => v !== undefined && v !== ''),
  ) as ListParams
}

export const useTeam = (params: ListParams) =>
  useQuery({
    queryKey: teamKeys.list(params),
    queryFn: async ({ signal }) =>
      (await apiClient.get<TeamPage>(base, { params: clean(params), signal })).data,
    placeholderData: keepPreviousData,
    staleTime: 15_000,
  })

export const useTeamSummary = () =>
  useQuery({
    queryKey: teamKeys.summary(),
    queryFn: async ({ signal }) =>
      (await apiClient.get<TeamSummary>(`${base}/summary`, { signal })).data,
    staleTime: 15_000,
  })

export const useTeamActivity = (params: ListParams, enabled = true) =>
  useQuery({
    queryKey: teamKeys.activity(params),
    queryFn: async ({ signal }) =>
      (
        await apiClient.get<{ items: TeamActivity[]; totalCount: number }>(`${base}/activity`, {
          params: clean(params),
          signal,
        })
      ).data,
    placeholderData: keepPreviousData,
    enabled,
  })

function useTeamMutation<TInput, TResult = void>(fn: (input: TInput) => Promise<TResult>) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: fn,
    onSuccess: () => queryClient.invalidateQueries({ queryKey: teamKeys.all }),
  })
}

/** Invites an Analyst. Role and organisation are set by the API, never by the browser. */
export const useInviteAnalyst = () =>
  useTeamMutation(
    async (body: { name: string; email: string }) =>
      (await apiClient.post<Invitation>(base, body)).data,
  )

export const useRenameMember = () =>
  useTeamMutation(async ({ id, name }: { id: string; name: string }) => {
    await apiClient.put(`${base}/${id}`, { name })
  })

export const useResendMemberInvitation = () =>
  useTeamMutation(
    async (id: string) =>
      (await apiClient.post<Invitation>(`${base}/${id}/resend-invitation`)).data,
  )

export const useSetMemberSuspended = () =>
  useTeamMutation(async ({ id, suspend }: { id: string; suspend: boolean }) => {
    await apiClient.post(`${base}/${id}/${suspend ? 'suspend' : 'reactivate'}`)
  })
