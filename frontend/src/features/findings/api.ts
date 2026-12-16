import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { apiClient } from '../../lib/api/client'
import type { ListParams } from '../admin/api'
import { findingKeys } from '../modules/findings-api'
import type { ApiFindingStatus, ApiSeverity, Paged } from '../modules/findings-api'

/** CSV / PDF export of the queue (same filters as the page). */
export const FINDINGS_EXPORT_URL = '/findings/export'

/** One row of the Findings page (all values plain text). */
export interface QueueFinding {
  id: string
  reference: string
  title: string
  note?: string | null
  moduleCode: string
  moduleName: string
  subModuleCode: string
  subModuleName: string
  severity: ApiSeverity
  /** 0–100, open findings only. */
  risk: number
  asset: string
  location?: string | null
  firstSeenAt: string
  lastSeenAt: string
  status: ApiFindingStatus
  assigneeId?: string | null
  assigneeName?: string | null
  comments: number
}

export interface QueueSeverityCounts {
  critical: number
  high: number
  medium: number
  low: number
  total: number
}

export interface QueueModule {
  code: string
  name: string
  open: number
  subModules: { code: string; name: string }[]
}

export interface QueueSummary {
  open: QueueSeverityCounts
  assignedToMe: number
  unassigned: number
  modules: QueueModule[]
}

export interface Assignee {
  id: string
  name: string
  role: string
}

export const queueKeys = {
  list: (params: ListParams) => [...findingKeys.all, 'queue', 'list', params] as const,
  summary: () => [...findingKeys.all, 'queue', 'summary'] as const,
  assignees: () => [...findingKeys.all, 'queue', 'assignees'] as const,
}

/** Empty values are left out, so the API sees only the filters in use. */
function clean(params: ListParams): ListParams {
  return Object.fromEntries(
    Object.entries(params).filter(([, v]) => v !== undefined && v !== ''),
  ) as ListParams
}

export const useFindingQueue = (params: ListParams) =>
  useQuery({
    queryKey: queueKeys.list(params),
    queryFn: async ({ signal }) =>
      (await apiClient.get<Paged<QueueFinding>>('/findings', { params: clean(params), signal }))
        .data,
    placeholderData: keepPreviousData,
  })

export const useFindingQueueSummary = () =>
  useQuery({
    queryKey: queueKeys.summary(),
    queryFn: async ({ signal }) =>
      (await apiClient.get<QueueSummary>('/findings/summary', { signal })).data,
  })

export const useFindingAssignees = () =>
  useQuery({
    queryKey: queueKeys.assignees(),
    queryFn: async ({ signal }) =>
      (await apiClient.get<Assignee[]>('/findings/assignees', { signal })).data,
    staleTime: 5 * 60_000,
  })

/** Gives a finding to a person, or to nobody (null). Refreshes every findings list and history. */
export function useAssignFinding() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, assigneeId }: { id: string; assigneeId: string | null }) => {
      await apiClient.put(`/findings/${encodeURIComponent(id)}/assignee`, { assigneeId })
    },
    onSuccess: () => queryClient.invalidateQueries({ queryKey: findingKeys.all }),
  })
}
