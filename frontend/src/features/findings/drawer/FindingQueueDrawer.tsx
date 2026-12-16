import { ExternalLink } from 'lucide-react'
import { Link } from 'react-router'
import { Badge, severityTone } from '../../../components/ui/Badge'
import { formatIst } from '../../../lib/datetime'
import { useModuleRegistry } from '../../catalog/api'
import { FindingEvidence } from '../../modules/FindingEvidence'
import { checkName } from '../../watchlist/profile/module-names'
import type { QueueFinding } from '../api'
import { RiskScore } from '../RiskScore'
import { DrawerShell } from './DrawerShell'
import { FindingTimeline } from './FindingTimeline'
import { TriageControls } from './TriageControls'

/**
 * Investigation drawer of the Findings page (FR-FND-04): summary, triage (status and assignee), the evidence the
 * finding is based on, and its timeline with comments. Recommendations are advisory only (FR-FND-06).
 */
export function FindingQueueDrawer({
  finding,
  onClose,
  canChangeStatus,
  canAssign,
  canComment,
}: {
  finding: QueueFinding | null
  onClose: () => void
  canChangeStatus: boolean
  canAssign: boolean
  canComment: boolean
}) {
  const { data: modules } = useModuleRegistry()
  const check = finding ? checkName(modules, finding.moduleCode, finding.subModuleCode) : undefined

  return (
    <DrawerShell
      open={finding !== null}
      label={finding?.reference}
      title={finding?.title ?? ''}
      onClose={onClose}
    >
      {finding && (
        <>
          <section className="border-b border-border px-5 py-4">
            <div className="mb-3 flex flex-wrap items-center gap-2">
              <Badge tone={severityTone(finding.severity)} dot>
                {finding.severity}
              </Badge>
              <RiskScore risk={finding.risk} />
            </div>
            {finding.note && (
              <p className="mb-3 text-[13px] text-muted-foreground">{finding.note}</p>
            )}
            <dl className="grid grid-cols-[8rem_1fr] gap-x-3 gap-y-2 text-[13px]">
              <dt className="text-muted-foreground">Module</dt>
              <dd className="min-w-0">
                {check?.to ? (
                  <Link
                    to={check.to}
                    className="inline-flex items-center gap-1 hover:text-primary hover:underline"
                  >
                    {finding.moduleName} › {finding.subModuleName}
                    <ExternalLink className="size-3" aria-hidden="true" />
                  </Link>
                ) : (
                  `${finding.moduleName} › ${finding.subModuleName}`
                )}
              </dd>
              <dt className="text-muted-foreground">Asset / indicator</dt>
              <dd className="min-w-0 font-mono text-[12.5px] break-all">{finding.asset}</dd>
              <dt className="text-muted-foreground">Location</dt>
              <dd>{finding.location ?? 'Not located'}</dd>
              <dt className="text-muted-foreground">First seen</dt>
              <dd>{formatIst(finding.firstSeenAt)}</dd>
              <dt className="text-muted-foreground">Last seen</dt>
              <dd>{formatIst(finding.lastSeenAt)}</dd>
            </dl>
          </section>
          <TriageControls
            finding={finding}
            canChangeStatus={canChangeStatus}
            canAssign={canAssign}
          />
          <FindingEvidence findingId={finding.id} />
          <FindingTimeline findingId={finding.id} canComment={canComment} />
          <p className="border-t border-border px-5 py-3 text-[11.5px] text-muted-foreground">
            Recommendations are advisory. SolvoSky never blocks, changes or tests your systems on
            its own.
          </p>
        </>
      )}
    </DrawerShell>
  )
}
