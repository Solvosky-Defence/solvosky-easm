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
  subNameOf: (code: string) => string
} {
  const { data, isLoading } = useModuleRegistry()
  const options = (data ?? [])
    .filter((m) => m.status !== 'Hidden')
    .sort((a, b) => a.displayOrder - b.displayOrder)
    .map((m) => ({ code: m.code, name: m.name, status: m.status }))

  const names = new Map((data ?? []).map((m) => [m.code, m.name]))
  // Sub-module codes are unique across modules; the catalogue's current names replace the old code names.
  const subNames = new Map(
    (data ?? []).flatMap((m) => m.subModules.map((s) => [s.code, s.name] as const)),
  )
  return {
    options,
    isLoading,
    nameOf: (code) => names.get(code) ?? code,
    subNameOf: (code) => subNames.get(code) ?? code,
  }
}
