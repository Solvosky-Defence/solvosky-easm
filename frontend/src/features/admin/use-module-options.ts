import { useModuleRegistry } from '../catalog/api'
import type { CatalogStatus } from '../catalog/api'

export interface ModuleOption {
  code: string
  name: string
  status: CatalogStatus
}

/**
 * Modules a subscription can include, straight from the catalogue API (never hard-coded – ADR 0002).
 * Hidden modules are left out; "Coming soon" ones are listed but marked.
 */
export function useModuleOptions(): {
  options: ModuleOption[]
  isLoading: boolean
  nameOf: (code: string) => string
} {
  const { data, isLoading } = useModuleRegistry()
  const options = (data ?? [])
    .filter((m) => m.status !== 'Hidden')
    .sort((a, b) => a.displayOrder - b.displayOrder)
    .map((m) => ({ code: m.code, name: m.name, status: m.status }))

  const names = new Map((data ?? []).map((m) => [m.code, m.name]))
  return { options, isLoading, nameOf: (code) => names.get(code) ?? code }
}
