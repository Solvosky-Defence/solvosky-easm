import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { apiClient } from '../../lib/api/client'
import { formatIst } from '../../lib/datetime'
import type { FindingStatus, ResultRow, RowActivity, Severity } from './types'

// Findings API (backend: Api/Controllers/FindingsController.cs, Application/Findings). Generic per
// {module}/{subModule}: the same calls serve every module table.

export type ApiFindingStatus = 'Open' | 'Fixed' | 'AcceptedRisk' | 'FalsePositive'
export type ApiSeverity = 'Low' | 'Medium' | 'High' | 'Critical'
export type FindingEventKind =
  | 'Created'
  | 'SeverityChanged'
  | 'StatusChanged'
  | 'Comment'
  | 'Reopened'
  | 'AutoResolved'
  | 'Assigned'
export type ScanStatus =
  'Queued' | 'Running' | 'Succeeded' | 'Partial' | 'Failed' | 'Cancelled' | 'Skipped'

export interface FindingRow {
  findingId: string
  reference: string
  severity: ApiSeverity
  status: ApiFindingStatus
  title: string
  note?: string | null
  firstSeenAt: string
  lastSeenAt: string
  comments: number
  /** Column values keyed by column key (plain text, numbers or string lists). */
  data: Record<string, string | number | string[] | null>
}

export interface Paged<T> {
  items: T[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
}

export interface CountItem {
  name: string
  value: number
}

export interface ScanBrief {
  id: string
  moduleCode: string
  subModuleCode?: string | null
  trigger: 'Onboarding' | 'Manual' | 'Auto'
  status: ScanStatus
  progressPercent: number
  createdAt: string
  startedAt?: string | null
  finishedAt?: string | null
}

export interface FindingSummary {
  total: number
  /** Counts per value of a row field: status, severity, detected (per day) and per sub-module fields. */
  groups: Record<string, CountItem[]>
  lastScan?: ScanBrief | null
}

export interface AssetEvidence {
  kind: string
  value: string
  rootDomain: string
  state: string
  firstSeenAt: string
  lastSeenAt: string
  lastCheckedAt: string
  sources: string[]
  addresses: string[]
  cnameChain: string[]
  isWildcard: boolean
  danglingCname: boolean
  hasNonPublicAddress: boolean
  httpStatus?: number | null
  httpsStatus?: number | null
  httpsRedirect?: boolean | null
  httpTitle?: string | null
  httpServer?: string | null
  probeError?: string | null
  probedAt?: string | null
}

export interface WhoisEvidence {
  domain: string
  source: string
  server: string
  registrar?: string | null
  registrarIanaId?: string | null
  registeredAt?: string | null
  registryUpdatedAt?: string | null
  expiresAt?: string | null
  remainingDays?: number | null
  expiryBand: string
  statusCodes: string[]
  nameServers: string[]
  privacyEnabled?: boolean | null
  dnssecSigned?: boolean | null
  hasTransferLock: boolean
  fetchedAt: string
  previousRegistrar?: string | null
  previousNameServers: string[]
  registrarChangedAt?: string | null
  nameServersChangedAt?: string | null
}

export interface FindingDetail {
  row: FindingRow
  moduleCode: string
  subModuleCode: string
  type: string
  autoResolvedAt?: string | null
  statusChangedAt?: string | null
  statusChangedByName?: string | null
  asset: AssetEvidence
  whois?: WhoisEvidence | null
}

export interface FindingEvent {
  id: string
  kind: FindingEventKind
  actorName?: string | null
  from?: string | null
  to?: string | null
  text?: string | null
  at: string
}

/** One change of the finding's asset as a scan saw it (values are module-shaped JSON). */
export interface AssetChange {
  id: string
  kind: string
  data: Record<string, unknown>
  scanId?: string | null
  observedAt: string
}

/** Data history of a finding: scans that saw it and the changes of its asset (newest first, 1 year). */
export interface FindingHistory {
  key: string
  evidence?: Record<string, unknown> | null
  seenInScans: number
  firstScanSeenAt?: string | null
  changes: AssetChange[]
}

export interface FieldChange {
  field: string
  from: unknown
  to: unknown
}

/** Fields that differ between an observation and the previous one of the same kind (all fields when first). */
export function changedFields(current: AssetChange, previous?: AssetChange): FieldChange[] {
  const keys = new Set([...Object.keys(current.data), ...Object.keys(previous?.data ?? {})])
  const result: FieldChange[] = []
  for (const field of keys) {
    const to = current.data[field]
    const from = previous?.data[field]
    if (JSON.stringify(to ?? null) !== JSON.stringify(from ?? null))
      result.push({ field, from, to })
  }
  return result
}

export interface FindingParams {
  page: number
  pageSize: number
  search?: string
  sort?: string
  status?: ApiFindingStatus
  severity?: ApiSeverity
  /** Column filters as "key:value" (sent as repeated filter=… parameters). */
  filter?: string[]
}

// ── Mapping between the API and the module table ───────────────────────────────────────────────

const STATUS_TO_UI: Record<ApiFindingStatus, FindingStatus> = {
  Open: 'Open',
  Fixed: 'Fixed',
  AcceptedRisk: 'Accept Risk',
  FalsePositive: 'False Positive',
}

const STATUS_TO_API: Record<FindingStatus, ApiFindingStatus> = {
  Open: 'Open',
  Fixed: 'Fixed',
  'Accept Risk': 'AcceptedRisk',
  'False Positive': 'FalsePositive',
}

export const toUiStatus = (status: ApiFindingStatus): FindingStatus => STATUS_TO_UI[status]
export const toApiStatus = (status: FindingStatus): ApiFindingStatus => STATUS_TO_API[status]
/** API severity → table severity; anything unexpected (e.g. an old "Info") is shown as Low. */
export function toUiSeverity(severity: string): Severity {
  const value = severity.toLowerCase()
  return value === 'critical' || value === 'high' || value === 'medium' ? value : 'low'
}

export const toApiSeverity = (severity: Severity): ApiSeverity =>
  (severity.charAt(0).toUpperCase() + severity.slice(1)) as ApiSeverity

/** Columns the API can sort on (FindingListQuery.SortFields); others stay unsorted in live mode. */
export const SORTABLE_KEYS = new Set([
  'id',
  'detected',
  'severity',
  'status',
  'subdomain',
  'domain',
  'asset',
  'state',
  'registrar',
  'remainingDays',
  'privacy',
  'expiresAt',
  'registeredAt',
  'issuedBy',
])

/**
 * Sort keys the API accepts for one sub-module page. "state" sorts by the asset's inventory state (New / Active),
 * which is the State column of Subdomain Mapper only; elsewhere a State column (e.g. Subdomain Takeover: Vulnerable /
 * Dangling / Safe) comes from the scan evidence and cannot be sorted on the server.
 */
export function sortableKeysFor(viewKey: string): ReadonlySet<string> {
  if (viewKey === 'assetscope/subdomain-mapper') return SORTABLE_KEYS
  const keys = new Set(SORTABLE_KEYS)
  keys.delete('state')
  return keys
}

/** A table row: column values plus the Alert ID, severity, status and the finding's ID for API calls. */
export function toResultRow(finding: FindingRow): ResultRow {
  const values: Record<string, string | number | string[]> = {}
  for (const [key, value] of Object.entries(finding.data)) {
    values[key] = value ?? ''
  }

  return {
    ...values,
    id: finding.reference,
    findingId: finding.findingId,
    severity: toUiSeverity(finding.severity),
    status: toUiStatus(finding.status),
    comments: finding.comments,
  }
}

const EVENT_TEXT: Record<FindingEventKind, (e: FindingEvent) => string> = {
  Created: (e) =>
    `Found by a scan${e.to ? ` (severity ${e.to})` : ''}${e.text ? `: ${e.text}` : ''}`,
  SeverityChanged: (e) =>
    `Severity changed from ${e.from ?? '—'} to ${e.to ?? '—'}${e.text ? `: ${e.text}` : ''}`,
  StatusChanged: (e) => `Status changed from ${e.from ?? '—'} to ${e.to ?? '—'}`,
  Comment: (e) => e.text ?? '',
  Reopened: (e) => `Re-opened: ${e.text ?? 'seen again by a scan'}`,
  AutoResolved: (e) => `Resolved automatically: ${e.text ?? 'no longer seen'}`,
  Assigned: (e) => e.text ?? 'Assignee changed',
}

/** History entries in the Comments & History dialog (oldest first; the dialog shows newest first). */
export function toActivity(events: FindingEvent[]): RowActivity[] {
  return events.map((e): RowActivity => ({
    at: formatIst(e.at),
    kind: e.kind === 'Comment' ? 'comment' : 'status',
    text: `${EVENT_TEXT[e.kind](e)}${e.actorName ? ` — ${e.actorName}` : e.kind === 'Comment' ? '' : ' — scanner'}`,
  }))
}

// ── Queries and mutations ───────────────────────────────────────────────────────────────────────

export const findingKeys = {
  all: ['findings'] as const,
  list: (module: string, sub: string, params: FindingParams) =>
    [...findingKeys.all, 'list', module, sub, params] as const,
  summary: (module: string, sub: string) => [...findingKeys.all, 'summary', module, sub] as const,
  filterOptions: (module: string, sub: string, keys: readonly string[]) =>
    [...findingKeys.all, 'filter-options', module, sub, keys] as const,
  detail: (id: string) => [...findingKeys.all, 'detail', id] as const,
  events: (id: string) => [...findingKeys.all, 'events', id] as const,
  history: (id: string) => [...findingKeys.all, 'history', id] as const,
}

const modulePath = (module: string, sub: string) =>
  `/modules/${encodeURIComponent(module)}/${encodeURIComponent(sub)}`

type QueryParams = Record<string, string | number | string[]>

function clean(params: Partial<FindingParams>): QueryParams {
  return Object.fromEntries(
    Object.entries(params).filter(
      ([, v]) => v !== undefined && v !== '' && !(Array.isArray(v) && v.length === 0),
    ),
  ) as QueryParams
}

/** Lists go as repeated parameters (filter=a&filter=b), the form the API binds to an array. */
const repeatLists = { indexes: null }

/** "key:value" column filters for the API, from the table's selections (empty values left out). */
export function columnFilters(selected: Record<string, string>): string[] {
  return Object.entries(selected)
    .filter(([, value]) => value !== '')
    .map(([key, value]) => `${key}:${value}`)
}

/** A column value with how many rows show it, for a filter dropdown. */
export interface FilterOption {
  name: string
  value: number
}

/** Values shown in the given columns of a module table (most common first), for its filter dropdowns. */
export function useFilterOptions(
  module: string,
  sub: string,
  keys: readonly string[],
  enabled: boolean,
) {
  return useQuery({
    queryKey: findingKeys.filterOptions(module, sub, keys),
    queryFn: async ({ signal }) =>
      (
        await apiClient.get<Record<string, FilterOption[]>>(
          `${modulePath(module, sub)}/filter-options`,
          { params: { keys: [...keys] }, paramsSerializer: repeatLists, signal },
        )
      ).data,
    enabled: enabled && keys.length > 0,
    staleTime: 60_000,
  })
}

export function useFindings(module: string, sub: string, params: FindingParams, enabled: boolean) {
  return useQuery({
    queryKey: findingKeys.list(module, sub, params),
    queryFn: async ({ signal }) =>
      (
        await apiClient.get<Paged<FindingRow>>(`${modulePath(module, sub)}/findings`, {
          params: clean(params),
          paramsSerializer: repeatLists,
          signal,
        })
      ).data,
    enabled,
    placeholderData: keepPreviousData,
    staleTime: 15_000,
  })
}

/** Cards and charts; refreshes every 10 seconds while the last scan is still running. */
export function useFindingSummary(module: string, sub: string, enabled: boolean) {
  return useQuery({
    queryKey: findingKeys.summary(module, sub),
    queryFn: async ({ signal }) =>
      (await apiClient.get<FindingSummary>(`${modulePath(module, sub)}/summary`, { signal })).data,
    enabled,
    staleTime: 15_000,
    refetchInterval: (query) => {
      const status = query.state.data?.lastScan?.status
      return status === 'Queued' || status === 'Running' ? 10_000 : false
    },
  })
}

export function useFinding(id: string | null) {
  return useQuery({
    queryKey: findingKeys.detail(id ?? ''),
    queryFn: async ({ signal }) =>
      (await apiClient.get<FindingDetail>(`/findings/${id}`, { signal })).data,
    enabled: !!id,
  })
}

export function useFindingEvents(id: string | null) {
  return useQuery({
    queryKey: findingKeys.events(id ?? ''),
    queryFn: async ({ signal }) =>
      (await apiClient.get<FindingEvent[]>(`/findings/${id}/events`, { signal })).data,
    enabled: !!id,
  })
}

export function useFindingHistory(id: string | null) {
  return useQuery({
    queryKey: findingKeys.history(id ?? ''),
    queryFn: async ({ signal }) =>
      (await apiClient.get<FindingHistory>(`/findings/${id}/history`, { signal })).data,
    enabled: !!id,
  })
}

export function useChangeFindingStatus() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, status }: { id: string; status: FindingStatus }) => {
      await apiClient.post(`/findings/${id}/status`, { status: toApiStatus(status) })
    },
    onSuccess: () => queryClient.invalidateQueries({ queryKey: findingKeys.all }),
  })
}

export function useAddFindingComment() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, text }: { id: string; text: string }) =>
      (await apiClient.post<FindingEvent>(`/findings/${id}/comments`, { text })).data,
    onSuccess: () => queryClient.invalidateQueries({ queryKey: findingKeys.all }),
  })
}

/** Downloads the CSV export with the table's current search, filters and sort. */
export async function downloadFindingsCsv(module: string, sub: string, params: FindingParams) {
  const { search, sort, status, severity, filter } = params
  const response = await apiClient.get<Blob>(`${modulePath(module, sub)}/export`, {
    params: clean({ search, sort, status, severity, filter, page: 1, pageSize: 25 }),
    paramsSerializer: repeatLists,
    responseType: 'blob',
    headers: { Accept: 'text/csv' },
    timeout: 60_000,
  })
  const disposition = String(response.headers['content-disposition'] ?? '')
  const name = /filename="?([^";]+)"?/i.exec(disposition)?.[1] ?? `${module}-${sub}.csv`
  const url = URL.createObjectURL(response.data)
  const link = document.createElement('a')
  link.href = url
  link.download = name
  document.body.append(link)
  link.click()
  link.remove()
  URL.revokeObjectURL(url)
}
