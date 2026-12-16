import { Link } from 'react-router'
import { useModuleRegistry } from '../../catalog/api'
import type { AssetProfile } from './api'
import { checkName } from './module-names'

/** Open alerts per security check, each linking to that module page. */
export function AlertsByCheck({ checks }: { checks: AssetProfile['alertsByCheck'] }) {
  const { data: modules } = useModuleRegistry()

  return (
    <section className="panel p-4" aria-label="Open alerts by check">
      <h3 className="mb-2 text-[14px] font-semibold">Open alerts by check</h3>
      {checks.length === 0 ? (
        <p className="py-2.5 text-[13px] font-medium text-emerald">No open alerts</p>
      ) : (
        <ul className="divide-y divide-border">
          {checks.map((c) => {
            const check = checkName(modules, c.moduleCode, c.subModuleCode)
            return (
              <li
                key={`${c.moduleCode}/${c.subModuleCode}`}
                className="flex items-center justify-between gap-4 py-2.5 text-[13px]"
              >
                {check.to ? (
                  <Link to={check.to} className="hover:text-primary hover:underline">
                    {check.label}
                  </Link>
                ) : (
                  <span>{check.label}</span>
                )}
                <span className="font-semibold tabular-nums text-critical">
                  {c.count.toLocaleString('en-IN')}
                </span>
              </li>
            )
          })}
        </ul>
      )}
    </section>
  )
}
