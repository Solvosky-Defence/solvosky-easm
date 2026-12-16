import type { ModuleDefinition } from '../../catalog/api'

/** "Surface Intelligence › Header Health" and a link to that module page, from the module registry. */
export function checkName(
  modules: ModuleDefinition[] | undefined,
  moduleCode: string,
  subModuleCode: string,
): { label: string; to?: string } {
  const module = modules?.find((m) => m.code === moduleCode)
  const sub = module?.subModules.find((s) => s.code === subModuleCode)
  if (!module) return { label: `${moduleCode} › ${subModuleCode}` }
  return {
    label: `${module.name} › ${sub?.name ?? subModuleCode}`,
    to: sub ? `/app/m/${module.routeKey}/${sub.routeKey}` : `/app/m/${module.routeKey}`,
  }
}
