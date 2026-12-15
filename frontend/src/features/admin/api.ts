import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { apiClient } from '../../lib/api/client'

// CPanel API (backend: Api/Controllers/Admin). Types mirror the DTOs in Application/Admin/AdminContracts.cs.
// Every call requires a Super Admin session from the CPanel login.

export type PlanTier = 'Starter' | 'Professional' | 'Enterprise'
export type SubscriptionTerm = 'Trial' | 'OneYear' | 'ThreeYears' | 'Custom'
export type SubscriptionStatus = 'Trial' | 'Active' | 'Paused' | 'Expired' | 'Cancelled'
export type OrganizationStatus = 'Active' | 'Suspended'
export type DisplayStatus = SubscriptionStatus | 'Suspended'
export type UserRole = 'SuperAdmin' | 'OrgAdmin' | 'Analyst'
export type UserStatus = 'PendingInvitation' | 'SetupPending' | 'Active' | 'Disabled'
export type VerificationStatus = 'Pending' | 'Verified' | 'Rejected'
export type ScanMode = 'Manual' | 'Auto'
export type ScanTrigger = 'Onboarding' | 'Manual' | 'Auto'
export type ScanStatus =
  'Queued' | 'Running' | 'Succeeded' | 'Partial' | 'Failed' | 'Cancelled' | 'Skipped'
export type ScanStepStatus = 'Succeeded' | 'Failed' | 'Skipped'
export type TakedownPriority = 'Critical' | 'High' | 'Medium' | 'Low'
export type TakedownStatus = 'SubmittedToHost' | 'InReview' | 'TakenDown' | 'Rejected'
export type SubscriptionAction =
  'Created' | 'Updated' | 'Renewed' | 'Paused' | 'Resumed' | 'ModulesChanged' | 'AllowancesChanged'

export interface Paged<T> {
  items: T[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
}

export interface Allowances {
  orgAdmins: number
  analysts: number
  identifiers: number
}

export interface OrganizationListItem {
  id: string
  reference?: string
  name: string
  rootDomain?: string
  plan: PlanTier
  moduleCount: number
  amount: number
  onboardedOn: string
  startsOn: string
  endsOn: string
  daysRemaining: number
  usage: Allowances
  allowances: Allowances
  organizationStatus: OrganizationStatus
  subscriptionStatus: SubscriptionStatus
  status: DisplayStatus
}

export interface OrganizationDetail extends Omit<OrganizationListItem, 'moduleCount'> {
  modules: string[]
  term: SubscriptionTerm
  scanningEnabled: boolean
  canScan: boolean
  createdAt: string
}

export interface SubscriptionEvent {
  id: string
  occurredAt: string
  action: SubscriptionAction
  plan: PlanTier
  modules: string[]
  term: SubscriptionTerm
  startsOn: string
  endsOn: string
  amount: number
  status: SubscriptionStatus
  allowances: Allowances
  /** Super Admin who made the change; null for system changes. */
  changedBy?: string | null
  /** What changed compared with the entry before, in plain words. */
  changes: string[]
}

export interface ModuleSetting {
  moduleCode: string
  mode: ScanMode
  lastRequestedAt?: string
}

export interface AdminUser {
  id: string
  reference?: string
  name: string
  email: string
  role: UserRole
  status: UserStatus
  organizationId?: string
  organizationName?: string
  invitationSentAt?: string
  invitationExpiresAt?: string
  invitationCount: number
  lastSignInAt?: string
  mfaEnabled: boolean
  createdAt: string
  /** Latest invitation e-mail for this user (only when e-mail delivery is on). */
  invitationEmailStatus?: EmailStatus
  /** Short error code of the latest attempt, e.g. smtp_auth_failed – never message content. */
  invitationEmailError?: string
}

export type EmailStatus = 'Pending' | 'Sending' | 'Retrying' | 'Sent' | 'Failed' | 'Cancelled'

export interface Identifier {
  id: string
  organizationId: string
  organizationName: string
  typeCode: string
  typeName: string
  value: string
  status: VerificationStatus
  submittedAt: string
  reviewedAt?: string
  reviewNote?: string
  lastScannedAt?: string
}

export interface IdentifierType {
  code: string
  name: string
  validationRule: string
}

export interface Takedown {
  id: string
  reference: string
  organizationId: string
  organizationName: string
  rootDomain?: string
  title: string
  vector: string
  targetUrl: string
  priority: TakedownPriority
  status: TakedownStatus
  filedOn: string
  dueOn: string
  latestNote?: string
  resolvedAt?: string
}

export interface Activity {
  id: string
  occurredAt: string
  organizationId?: string
  organizationName?: string
  action: string
  summary: string
  actorUserId?: string
  actorName?: string
}

export interface Overview {
  organizations: number
  activeOrganizations: number
  trialOrganizations: number
  expiringWithin30Days: number
  users: number
  identifiers: number
  pendingIdentifiers: number
  openTakedowns: number
  recentActivity: Activity[]
}

/**
 * Result of an invitation or re-invitation. With e-mail delivery on, the temporary password goes only to the user's
 * inbox (`emailQueued`) and is never sent to the browser; otherwise it is returned once – never stored in the browser.
 */
export interface Invitation {
  userId: string
  reference?: string
  email: string
  temporaryPassword?: string | null
  expiresAt?: string | null
  emailQueued?: boolean
}

export interface ListParams {
  page?: number
  pageSize?: number
  sort?: string
  search?: string
  [filter: string]: string | number | boolean | undefined
}

/** One scan run (GET /admin/scans). Mirrors ScanListItemDto in Application/Scanning/ScanAdministration.cs. */
export interface ScanListItem {
  id: string
  organizationId: string
  organizationName?: string | null
  moduleCode: string
  subModuleCode?: string | null
  trigger: ScanTrigger
  status: ScanStatus
  progressPercent: number
  targetsDone: number
  targetsTotal: number
  assetsFound: number
  findingsOpened: number
  findingsResolved: number
  errorCode?: string | null
  cancelRequested: boolean
  requestedByName?: string | null
  createdAt: string
  startedAt?: string | null
  finishedAt?: string | null
}

export interface ScanStep {
  step: string
  target: string
  status: ScanStepStatus
  items: number
  durationMs: number
  errorCode?: string | null
  at: string
}

export interface ScanDetail {
  scan: ScanListItem
  steps: ScanStep[]
}

export interface ScanningStatus {
  enabled: boolean
  dailyManualLimit: number
  queued: number
  running: number
  /** When the longest-waiting due scan was queued; minutes of waiting mean no Worker is running. */
  oldestWaitingSince?: string | null
}

export interface StartScanResult {
  scanId: string
  status: ScanStatus
  alreadyQueued: boolean
  requestedAt: string
}

/** A scan is still waiting or running: lists poll while one is. */
export const isScanActive = (status: ScanStatus) => status === 'Queued' || status === 'Running'

// ── Labels ────────────────────────────────────────────────────────────────────────────────────────────

export const TERM_LABELS: Record<SubscriptionTerm, string> = {
  Trial: 'Free trial – 15 days',
  OneYear: '1 year subscription',
  ThreeYears: '3 year subscription',
  Custom: 'Custom dates',
}

export const ROLE_LABELS: Record<UserRole, string> = {
  SuperAdmin: 'Super Admin',
  OrgAdmin: 'Org Admin',
  Analyst: 'Analyst',
}

export const USER_STATUS_LABELS: Record<UserStatus, string> = {
  PendingInvitation: 'Invited',
  SetupPending: 'Setting up',
  Active: 'Active',
  Disabled: 'Suspended',
}

export const TAKEDOWN_STATUS_LABELS: Record<TakedownStatus, string> = {
  SubmittedToHost: 'Submitted to host',
  InReview: 'In review',
  TakenDown: 'Taken down',
  Rejected: 'Rejected',
}

export const ACTION_LABELS: Record<SubscriptionAction, string> = {
  Created: 'Created',
  Updated: 'Updated',
  Renewed: 'Renewed',
  Paused: 'Paused',
  Resumed: 'Resumed',
  ModulesChanged: 'Modules changed',
  AllowancesChanged: 'Allowances changed',
}

// ── Queries ───────────────────────────────────────────────────────────────────────────────────────────

const base = '/admin'

function clean(params: ListParams): ListParams {
  return Object.fromEntries(
    Object.entries(params).filter(([, v]) => v !== undefined && v !== ''),
  ) as ListParams
}

async function get<T>(url: string, params?: ListParams, signal?: AbortSignal): Promise<T> {
  return (await apiClient.get<T>(url, { params: params ? clean(params) : undefined, signal })).data
}

export const adminKeys = {
  all: ['admin'] as const,
  overview: () => [...adminKeys.all, 'overview'] as const,
  organizations: (params: ListParams) => [...adminKeys.all, 'organizations', params] as const,
  organization: (id: string) => [...adminKeys.all, 'organization', id] as const,
  history: (id: string, params: ListParams = {}) =>
    [...adminKeys.all, 'organization', id, 'history', params] as const,
  moduleSettings: (id: string) => [...adminKeys.all, 'organization', id, 'modules'] as const,
  users: (params: ListParams) => [...adminKeys.all, 'users', params] as const,
  identifiers: (params: ListParams) => [...adminKeys.all, 'identifiers', params] as const,
  identifierTypes: () => [...adminKeys.all, 'identifier-types'] as const,
  takedowns: (params: ListParams) => [...adminKeys.all, 'takedowns', params] as const,
  activity: (params: ListParams) => [...adminKeys.all, 'activity', params] as const,
  scans: (params: ListParams) => [...adminKeys.all, 'scans', params] as const,
  scan: (id: string) => [...adminKeys.all, 'scan', id] as const,
  scanning: () => [...adminKeys.all, 'scanning'] as const,
}

const list = { placeholderData: keepPreviousData, staleTime: 15_000 }

export const useOverview = () =>
  useQuery({
    queryKey: adminKeys.overview(),
    queryFn: ({ signal }) => get<Overview>(`${base}/overview`, undefined, signal),
    staleTime: 15_000,
  })

export const useOrganizations = (params: ListParams) =>
  useQuery({
    queryKey: adminKeys.organizations(params),
    queryFn: ({ signal }) =>
      get<Paged<OrganizationListItem>>(`${base}/organizations`, params, signal),
    ...list,
  })

export const useOrganization = (id: string | undefined) =>
  useQuery({
    queryKey: adminKeys.organization(id ?? ''),
    queryFn: ({ signal }) =>
      get<OrganizationDetail>(`${base}/organizations/${id}`, undefined, signal),
    enabled: !!id,
  })

/** Subscription history (newest first); `params` may hold the `from` / `to` date range. */
export const useSubscriptionHistory = (id: string, params: ListParams = {}) =>
  useQuery({
    queryKey: adminKeys.history(id, params),
    queryFn: ({ signal }) =>
      get<SubscriptionEvent[]>(`${base}/organizations/${id}/subscription-history`, params, signal),
    placeholderData: keepPreviousData,
  })

export const useModuleSettings = (id: string) =>
  useQuery({
    queryKey: adminKeys.moduleSettings(id),
    queryFn: ({ signal }) =>
      get<ModuleSetting[]>(`${base}/organizations/${id}/modules`, undefined, signal),
  })

export const useUsers = (params: ListParams) =>
  useQuery({
    queryKey: adminKeys.users(params),
    queryFn: ({ signal }) => get<Paged<AdminUser>>(`${base}/users`, params, signal),
    ...list,
  })

export const useIdentifiers = (params: ListParams) =>
  useQuery({
    queryKey: adminKeys.identifiers(params),
    queryFn: ({ signal }) => get<Paged<Identifier>>(`${base}/identifiers`, params, signal),
    ...list,
  })

export const useIdentifierTypes = () =>
  useQuery({
    queryKey: adminKeys.identifierTypes(),
    queryFn: ({ signal }) => get<IdentifierType[]>(`${base}/identifiers/types`, undefined, signal),
    staleTime: 10 * 60_000,
  })

export const useTakedowns = (params: ListParams) =>
  useQuery({
    queryKey: adminKeys.takedowns(params),
    queryFn: ({ signal }) => get<Paged<Takedown>>(`${base}/takedowns`, params, signal),
    ...list,
  })

export const useActivity = (params: ListParams) =>
  useQuery({
    queryKey: adminKeys.activity(params),
    queryFn: ({ signal }) => get<Paged<Activity>>(`${base}/activity`, params, signal),
    ...list,
  })

/** Scan list; refreshes every 5 seconds while a listed scan is queued or running. */
export const useScans = (params: ListParams) =>
  useQuery({
    queryKey: adminKeys.scans(params),
    queryFn: ({ signal }) => get<Paged<ScanListItem>>(`${base}/scans`, params, signal),
    ...list,
    refetchInterval: (query) =>
      query.state.data?.items.some((s) => isScanActive(s.status)) ? 5_000 : false,
  })

export const useScan = (id: string | null) =>
  useQuery({
    queryKey: adminKeys.scan(id ?? ''),
    queryFn: ({ signal }) => get<ScanDetail>(`${base}/scans/${id}`, undefined, signal),
    enabled: !!id,
    refetchInterval: (query) =>
      query.state.data && isScanActive(query.state.data.scan.status) ? 3_000 : false,
  })

export const useScanningStatus = () =>
  useQuery({
    queryKey: adminKeys.scanning(),
    queryFn: ({ signal }) => get<ScanningStatus>(`${base}/scanning`, undefined, signal),
    staleTime: 10_000,
    refetchInterval: 15_000,
  })

// ── Mutations ─────────────────────────────────────────────────────────────────────────────────────────

export interface IdentifierInput {
  type: string
  value: string
}

export interface CreateOrganizationInput {
  name: string
  plan: PlanTier
  allowances: Allowances
  term: SubscriptionTerm
  startsOn: string
  endsOn?: string
  amount: number
  modules: string[]
  identifiers: IdentifierInput[]
  firstAdmin?: { name: string; email: string }
}

export interface SubscriptionInput {
  plan: PlanTier
  modules: string[]
  term: SubscriptionTerm
  startsOn: string
  endsOn?: string
  amount: number
}

/**
 * Wraps a mutation: after success every CPanel query is refreshed (lists, details, overview and activity all
 * change together – the audit log records every action).
 */
function useAdminMutation<TInput, TResult = void>(fn: (input: TInput) => Promise<TResult>) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: fn,
    onSuccess: () => queryClient.invalidateQueries({ queryKey: adminKeys.all }),
  })
}

const post = async <T>(url: string, body?: unknown) => (await apiClient.post<T>(url, body)).data
const put = async (url: string, body: unknown) => {
  await apiClient.put(url, body)
}
const del = async (url: string) => {
  await apiClient.delete(url)
}

export const useCreateOrganization = () =>
  useAdminMutation((input: CreateOrganizationInput) =>
    post<{ id: string; reference: string; firstAdmin?: Invitation }>(
      `${base}/organizations`,
      input,
    ),
  )

export const useUpdateOrganization = () =>
  useAdminMutation(
    ({
      id,
      ...body
    }: {
      id: string
      name: string
      onboardedOn: string
      modules: string[]
      allowances: Allowances
    }) => put(`${base}/organizations/${id}`, body),
  )

/** Deletes an organisation; withResults = true also deletes every scan result of it for good. */
export const useDeleteOrganization = () =>
  useAdminMutation(({ id, withResults }: { id: string; withResults: boolean }) =>
    del(`${base}/organizations/${encodeURIComponent(id)}${withResults ? '?withResults=true' : ''}`),
  )

export const useSetOrganizationSuspended = () =>
  useAdminMutation(({ id, suspend }: { id: string; suspend: boolean }) =>
    post(`${base}/organizations/${id}/${suspend ? 'suspend' : 'reactivate'}`),
  )

export const useChangeSubscription = () =>
  useAdminMutation(
    ({ id, ...body }: SubscriptionInput & { id: string; status: SubscriptionStatus }) =>
      put(`${base}/organizations/${id}/subscription`, body),
  )

export const useRenewSubscription = () =>
  useAdminMutation(
    ({
      id,
      ...body
    }: Omit<SubscriptionInput, 'plan' | 'modules'> & {
      id: string
      keepPackage: boolean
      plan?: PlanTier
      modules?: string[]
    }) => post(`${base}/organizations/${id}/subscription/renew`, body),
  )

export const useSetSubscriptionPaused = () =>
  useAdminMutation(({ id, pause }: { id: string; pause: boolean }) =>
    post(`${base}/organizations/${id}/subscription/${pause ? 'pause' : 'resume'}`),
  )

export const useSetScanning = () =>
  useAdminMutation(({ id, enabled }: { id: string; enabled: boolean }) =>
    post(`${base}/organizations/${id}/scanning/${enabled ? 'enable' : 'pause'}`),
  )

export const useSetScanMode = () =>
  useAdminMutation(({ id, moduleCode, mode }: { id: string; moduleCode: string; mode: ScanMode }) =>
    put(`${base}/organizations/${id}/modules/${encodeURIComponent(moduleCode)}/scan-mode`, {
      mode,
    }),
  )

/** Scan now: a module, or one of its sub-modules. A refused scan is a 422 with the reason. */
export const useStartScan = () =>
  useAdminMutation(
    ({
      id,
      moduleCode,
      subModuleCode,
    }: {
      id: string
      moduleCode: string
      subModuleCode?: string
    }) => post<StartScanResult>(`${base}/organizations/${id}/scans`, { moduleCode, subModuleCode }),
  )

export const useCancelScan = () =>
  useAdminMutation((id: string) => post(`${base}/scans/${id}/cancel`))

/** Platform kill switch: off stops every scan at once. */
export const useSetScanningEnabled = () =>
  useAdminMutation(async (enabled: boolean) => {
    const response = await apiClient.put<ScanningStatus>(`${base}/scanning/kill-switch`, {
      enabled,
    })
    return response.data
  })

export const useAddIdentifiers = () =>
  useAdminMutation(
    ({ organizationId, items }: { organizationId: string; items: IdentifierInput[] }) =>
      post<{ added: number }>(`${base}/organizations/${organizationId}/identifiers`, { items }),
  )

export const useReviewIdentifier = () =>
  useAdminMutation(({ id, approve, note }: { id: string; approve: boolean; note?: string }) =>
    post(`${base}/identifiers/${id}/review`, { approve, note }),
  )

/**
 * Removes an identifier. withResults = false: only the identifier (no longer scanned; what was found stays in the
 * tool). withResults = true: the identifier and every result found for it are deleted for good.
 */
export const useRemoveIdentifier = () =>
  useAdminMutation(({ id, withResults }: { id: string; withResults: boolean }) =>
    del(`${base}/identifiers/${encodeURIComponent(id)}${withResults ? '?withResults=true' : ''}`),
  )

export const useCreateUser = () =>
  useAdminMutation(
    (input: { organizationId: string; name: string; email: string; role: UserRole }) =>
      post<Invitation>(`${base}/users`, input),
  )

export const useUpdateUser = () =>
  useAdminMutation(({ id, ...body }: { id: string; name: string; role: UserRole }) =>
    put(`${base}/users/${id}`, body),
  )

export const useSetUserSuspended = () =>
  useAdminMutation(({ id, suspend }: { id: string; suspend: boolean }) =>
    post(`${base}/users/${id}/${suspend ? 'suspend' : 'reactivate'}`),
  )

export const useResendInvitation = () =>
  useAdminMutation((id: string) => post<Invitation>(`${base}/users/${id}/resend-invitation`))

export const useFileTakedown = () =>
  useAdminMutation(
    (input: {
      organizationId: string
      title: string
      vector: string
      targetUrl: string
      priority: TakedownPriority
      dueOn: string
    }) => post<{ id: string; reference: string }>(`${base}/takedowns`, input),
  )

export const useUpdateTakedown = () =>
  useAdminMutation(({ id, status, note }: { id: string; status: TakedownStatus; note?: string }) =>
    put(`${base}/takedowns/${id}/status`, { status, note }),
  )
