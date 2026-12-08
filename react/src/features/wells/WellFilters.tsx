import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Select } from '@/components/ui/select'
import { listKinds, useClasses, useLiftTypes, useListItems, useOperators, useStatuses } from '@/features/setup/api'
import type { WellQuery } from './api'

interface Props {
  query: WellQuery
  onChange: (change: Partial<WellQuery>) => void
}

interface Option {
  id: string
  name: string
}

function Filter({
  id,
  label,
  value,
  options,
  onChange,
}: {
  id: string
  label: string
  value: string | undefined
  options: Option[] | undefined
  onChange: (value: string | undefined) => void
}) {
  return (
    <div className="w-44">
      <Label htmlFor={id}>{label}</Label>
      <Select id={id} value={value ?? ''} onChange={(e) => onChange(e.target.value || undefined)}>
        <option value="">Any</option>
        {options?.map((x) => (
          <option key={x.id} value={x.id}>
            {x.name}
          </option>
        ))}
      </Select>
    </div>
  )
}

/** The well list's filters. Inactive list entries stay available, since wells may still carry them. */
export function WellFilters({ query, onChange }: Props) {
  const operators = useOperators()
  const statuses = useStatuses()
  const classes = useClasses()
  const liftTypes = useLiftTypes()
  const routes = useListItems(listKinds.route)
  const foremen = useListItems(listKinds.foreman)

  return (
    <div className="mb-4 flex flex-wrap gap-3">
      <Filter id="filter-operator" label="Operator" value={query.operatorId} options={operators.data} onChange={(operatorId) => onChange({ operatorId })} />
      <Filter id="filter-status" label="Status" value={query.statusId} options={statuses.data} onChange={(statusId) => onChange({ statusId })} />
      <Filter id="filter-class" label="Class" value={query.classId} options={classes.data} onChange={(classId) => onChange({ classId })} />
      <Filter id="filter-lift" label="Lift type" value={query.liftTypeId} options={liftTypes.data} onChange={(liftTypeId) => onChange({ liftTypeId })} />
      <Filter id="filter-route" label="Route" value={query.routeId} options={routes.data} onChange={(routeId) => onChange({ routeId })} />
      <Filter id="filter-foreman" label="Foreman" value={query.foremanId} options={foremen.data} onChange={(foremanId) => onChange({ foremanId })} />
      <div className="w-20">
        <Label htmlFor="filter-state">State</Label>
        <Input
          id="filter-state"
          maxLength={2}
          placeholder="TX"
          value={query.state ?? ''}
          onChange={(e) => onChange({ state: e.target.value.toUpperCase() || undefined })}
        />
      </div>
    </div>
  )
}
