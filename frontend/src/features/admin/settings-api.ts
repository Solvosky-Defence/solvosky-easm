import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { apiClient } from '../../lib/api/client'
import { catalogKeys } from '../catalog/api'
import type { CatalogStatus } from '../catalog/api'
import { workspaceKeys } from '../workspace/api'
import { adminKeys } from './api'
import type { Allowances, PlanTier } from './api'
import { DEFAULT_TRIAL_DAYS, PLAN_DEFAULTS } from './format'

// CPanel → Platform settings (backend: Api/Controllers/Admin/AdminSettingsController.cs). Types mirror the DTOs in
// Application/Settings/SettingsContracts.cs. The API checks every limit again and answers with the saved values.

export interface LastChange {
  at: string
  by?: string
}

export interface GeneralSettings {
  trialDays: number
  invitationExpiryHours: number
  timeZone: string
}

export interface GeneralSettingsResponse extends GeneralSettings {
  timeZones: string[]
  lastChange?: LastChange
}

export interface ScanningSettings {
  dailyManualLimit: number
  autoScans: boolean
  autoIntervalHours: number
  parallelScans: number
  dnsPerSecond: number
  httpPerSecond: number
  portScan: boolean
  wafProbe: boolean
  ipLocation: boolean
}

export interface ScanningSettingsResponse extends ScanningSettings {
  /** Fields nobody has changed here yet: they follow the server's configuration. */
  serverDefaults: (keyof ScanningSettings)[]
  lastChange?: LastChange
}

export interface SubModuleSettings {
  code: string
  name: string
  status: CatalogStatus
  hasScanner: boolean
}

export interface ModuleSettings extends SubModuleSettings {
  iconKey: string
  subModules: SubModuleSettings[]
}

export interface ModuleSettingsResponse {
  modules: ModuleSettings[]
  lastChange?: LastChange
}

export interface PlanSettings extends Allowances {
  plan: PlanTier
  /** Modules selected for a new organization with this plan. */
  modules: string[]
}

export interface PlanSettingsResponse {
  plans: PlanSettings[]
  lastChange?: LastChange
}

export interface IdentifierTypeSettings {
  code: string
  name: string
  validationRule: string
  isActive: boolean
  /** Identifiers of this type in all organizations; they stay when the type is switched off. */
  inUse: number
}

export interface IdentifierTypeSettingsResponse {
  types: IdentifierTypeSettings[]
  lastChange?: LastChange
}

const base = '/admin/settings'

const settingsKeys = {
  general: [...adminKeys.all, 'settings', 'general'] as const,
  scanning: [...adminKeys.all, 'settings', 'scanning'] as const,
  modules: [...adminKeys.all, 'settings', 'modules'] as const,
  plans: [...adminKeys.all, 'settings', 'plans'] as const,
  identifierTypes: [...adminKeys.all, 'settings', 'identifier-types'] as const,
}

export const useGeneralSettings = () =>
  useQuery({
    queryKey: settingsKeys.general,
    queryFn: async ({ signal }) =>
      (await apiClient.get<GeneralSettingsResponse>(`${base}/general`, { signal })).data,
    staleTime: 60_000,
  })

/** Current trial length for the subscription forms; the API sets the final end date. */
export const useTrialDays = (): number => useGeneralSettings().data?.trialDays ?? DEFAULT_TRIAL_DAYS

export const useScanningSettings = () =>
  useQuery({
    queryKey: settingsKeys.scanning,
    queryFn: async ({ signal }) =>
      (await apiClient.get<ScanningSettingsResponse>(`${base}/scanning`, { signal })).data,
    staleTime: 15_000,
  })

export const useModuleSettings = () =>
  useQuery({
    queryKey: settingsKeys.modules,
    queryFn: async ({ signal }) =>
      (await apiClient.get<ModuleSettingsResponse>(`${base}/modules`, { signal })).data,
    staleTime: 15_000,
  })

export const usePlanSettings = () =>
  useQuery({
    queryKey: settingsKeys.plans,
    queryFn: async ({ signal }) =>
      (await apiClient.get<PlanSettingsResponse>(`${base}/plans`, { signal })).data,
    staleTime: 60_000,
  })

/** Defaults of a plan for the organization form; the built-in ones until the saved ones are loaded. */
export function usePlanDefaults(): (plan: PlanTier) => PlanSettings {
  const { data } = usePlanSettings()
  return (plan) =>
    data?.plans.find((p) => p.plan === plan) ?? { plan, ...PLAN_DEFAULTS[plan], modules: [] }
}

export const useIdentifierTypeSettings = () =>
  useQuery({
    queryKey: settingsKeys.identifierTypes,
    queryFn: async ({ signal }) =>
      (await apiClient.get<IdentifierTypeSettingsResponse>(`${base}/identifier-types`, { signal }))
        .data,
    staleTime: 15_000,
  })

/** Saves, shows the answer at once and refreshes everything that depends on the setting. */
function useSave<TInput, TResult>(
  key: readonly string[],
  also: readonly (readonly string[])[],
  save: (input: TInput) => Promise<TResult>,
) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: save,
    onSuccess: (result) => {
      queryClient.setQueryData(key, result)
      for (const queryKey of also) void queryClient.invalidateQueries({ queryKey })
    },
  })
}

export const useSaveGeneralSettings = () =>
  useSave(
    settingsKeys.general,
    [workspaceKeys.me, [...adminKeys.all, 'activity']],
    async (input: GeneralSettings) =>
      (await apiClient.put<GeneralSettingsResponse>(`${base}/general`, input)).data,
  )

export const useSaveScanningSettings = () =>
  useSave(
    settingsKeys.scanning,
    [adminKeys.scanning(), [...adminKeys.all, 'activity']],
    async (input: ScanningSettings) =>
      (await apiClient.put<ScanningSettingsResponse>(`${base}/scanning`, input)).data,
  )

const moduleViews = () => [
  catalogKeys.modules,
  workspaceKeys.modules,
  [...adminKeys.all, 'activity'],
]

export interface ModuleUpdate {
  code: string
  name: string
  status: CatalogStatus
  subModules: { code: string; name: string; status: CatalogStatus }[]
}

export const useSaveModule = () =>
  useSave(settingsKeys.modules, moduleViews(), async ({ code, ...body }: ModuleUpdate) => {
    const url = `${base}/modules/${encodeURIComponent(code)}`
    return (await apiClient.put<ModuleSettingsResponse>(url, body)).data
  })

export const useReorderModules = () =>
  useSave(
    settingsKeys.modules,
    moduleViews(),
    async (codes: string[]) =>
      (await apiClient.put<ModuleSettingsResponse>(`${base}/module-order`, { codes })).data,
  )

export const useSavePlan = () =>
  useSave(
    settingsKeys.plans,
    [[...adminKeys.all, 'activity']],
    async ({ plan, ...body }: PlanSettings) =>
      (await apiClient.put<PlanSettingsResponse>(`${base}/plans/${plan}`, body)).data,
  )

export const useSaveIdentifierTypes = () =>
  useSave(
    settingsKeys.identifierTypes,
    // Names are shown in every identifier list, so refresh those too.
    [
      adminKeys.identifierTypes(),
      [...adminKeys.all, 'identifiers'],
      [...adminKeys.all, 'activity'],
    ],
    async (types: { code: string; name: string; isActive: boolean }[]) =>
      (await apiClient.put<IdentifierTypeSettingsResponse>(`${base}/identifier-types`, { types }))
        .data,
  )
