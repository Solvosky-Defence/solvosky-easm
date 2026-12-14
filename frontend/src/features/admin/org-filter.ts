import type { AdminFilter } from './AdminTable'
import { useOrganizations } from './api'

/**
 * "Organization" filter for CPanel tables that list rows of several organisations (sent to the API as
 * organizationId). Empty when the table belongs to one organisation, so the filter only appears where the column does.
 */
export function useOrganizationFilter<T>(show: boolean): AdminFilter<T>[] {
  const { data } = useOrganizations({ pageSize: 100, sort: 'name' })
  if (!show) return []
  return [
    {
      key: 'organizationId',
      label: 'Organization',
      options: (data?.items ?? []).map((o) => ({ value: o.id, label: o.name })),
    },
  ]
}
