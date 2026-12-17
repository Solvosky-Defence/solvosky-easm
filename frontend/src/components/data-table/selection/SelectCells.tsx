import type { RowSelection } from './use-row-selection'
import { SelectCheckbox } from './SelectCheckbox'

/** Header cell: ticks or unticks every selectable row on this page. */
export function SelectAllCell({ ids, selection }: { ids: string[]; selection: RowSelection }) {
  const ticked = ids.filter((id) => selection.has(id)).length
  const all = ids.length > 0 && ticked === ids.length
  return (
    <th scope="col" className="w-12 px-4 py-3">
      <SelectCheckbox
        label={all ? 'Untick all rows on this page' : 'Tick all rows on this page'}
        checked={all}
        mixed={ticked > 0 && !all}
        disabled={ids.length === 0 || (!all && selection.full && ticked === 0)}
        onChange={() => selection.setMany(ids, !all)}
      />
    </th>
  )
}

/** Row cell: ticks or unticks one row; rows without an ID (nothing to act on) cannot be ticked. */
export function SelectRowCell({
  id,
  label,
  selection,
}: {
  id: string | undefined
  label: string
  selection: RowSelection
}) {
  const checked = !!id && selection.has(id)
  return (
    <td className="w-12 px-4 py-3.5 align-middle">
      <SelectCheckbox
        label={`${checked ? 'Untick' : 'Tick'} ${label}`}
        checked={checked}
        disabled={!id || (!checked && selection.full)}
        onChange={() => id && selection.toggle(id)}
      />
    </td>
  )
}
