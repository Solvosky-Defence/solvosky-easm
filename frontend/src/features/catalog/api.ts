import { useQuery } from '@tanstack/react-query'
import { apiClient } from '../../lib/api/client'

export type CatalogStatus = 'Active' | 'Beta' | 'ComingSoon' | 'Hidden'

/** Result table column from the catalogue (SRS FR-DYN-15). `kind` decides how cells look. */
export interface ColumnDefinition {
  key: string
  header: string
  kind: string
  isOptional: boolean
  isSortable: boolean
}

export interface SubModule {
  code: string
  name: string
  routeKey: string
  status: CatalogStatus
  displayOrder: number
  columns?: ColumnDefinition[]
}

export interface ModuleDefinition {
  code: string
  name: string
  description?: string
  iconKey: string
  routeKey: string
  status: CatalogStatus
  displayOrder: number
  subModules: SubModule[]
}

export const catalogKeys = {
  modules: ['ref', 'catalog', 'modules'] as const,
}

async function fetchModules(signal: AbortSignal): Promise<ModuleDefinition[]> {
  const response = await apiClient.get<ModuleDefinition[]>('/catalog/modules', { signal })
  return response.data
}

/**
 * Module registry from the API (SRS FR-DYN-01). The sidebar and module pages are built from this –
 * labels, order and status are never hard-coded in the frontend (ADR 0002).
 */
export function useModuleRegistry() {
  return useQuery({
    queryKey: catalogKeys.modules,
    queryFn: ({ signal }) => fetchModules(signal),
    staleTime: 5 * 60_000,
  })
}

/** Finds a module and (optionally) one of its sub-pages by route keys. */
export function findModulePage(
  modules: ModuleDefinition[] | undefined,
  moduleKey: string | undefined,
  subKey: string | undefined,
): { module?: ModuleDefinition; subModule?: SubModule } {
  const module = modules?.find((m) => m.routeKey === moduleKey)
  const subModule =
    module && subKey ? module.subModules.find((s) => s.routeKey === subKey) : undefined
  return { module, subModule }
}
