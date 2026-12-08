import { SelectField, TextField } from '@/components/ui/form-fields'
import {
  listKinds,
  offered,
  useBatteries,
  useClasses,
  useLiftTypes,
  useListItems,
  useStatuses,
} from '@/features/setup/api'
import type { Assignment, AssignmentInput } from './api'
import { todayIso } from './format'

/** The dated part of a completion as a form holds it: every value is text, blank when not chosen. */
export interface AssignmentForm {
  effectiveDate: string
  statusId: string
  classId: string
  liftTypeId: string
  batteryId: string
  areaOfficeId: string
  superintendentId: string
  foremanId: string
  engineerId: string
  routeId: string
  comments: string
}

export function emptyAssignment(): AssignmentForm {
  return {
    effectiveDate: todayIso(),
    statusId: '',
    classId: '',
    liftTypeId: '',
    batteryId: '',
    areaOfficeId: '',
    superintendentId: '',
    foremanId: '',
    engineerId: '',
    routeId: '',
    comments: '',
  }
}

export function assignmentToForm(a: Assignment): AssignmentForm {
  return {
    effectiveDate: a.effectiveDate,
    statusId: a.status.id,
    classId: a.class?.id ?? '',
    liftTypeId: a.liftType?.id ?? '',
    batteryId: a.battery?.id ?? '',
    areaOfficeId: a.areaOffice?.id ?? '',
    superintendentId: a.superintendent?.id ?? '',
    foremanId: a.foreman?.id ?? '',
    engineerId: a.engineer?.id ?? '',
    routeId: a.route?.id ?? '',
    comments: a.comments ?? '',
  }
}

export function formToAssignment(form: AssignmentForm): AssignmentInput {
  return {
    effectiveDate: form.effectiveDate,
    statusId: form.statusId,
    classId: form.classId || null,
    liftTypeId: form.liftTypeId || null,
    batteryId: form.batteryId || null,
    areaOfficeId: form.areaOfficeId || null,
    superintendentId: form.superintendentId || null,
    foremanId: form.foremanId || null,
    engineerId: form.engineerId || null,
    routeId: form.routeId || null,
    comments: form.comments.trim() || null,
  }
}

interface Props {
  /** Prefix for the field ids, so two sets of these fields never clash on a page. */
  idPrefix: string
  value: AssignmentForm
  onChange: (value: AssignmentForm) => void
  /**
   * The entry being corrected, if any. An inactive list entry it already uses stays on offer,
   * so correcting a date does not force a different foreman.
   */
  keep?: AssignmentForm
  error?: unknown
}

function Options({ entries }: { entries: { id: string; name: string; isActive: boolean }[] }) {
  return (
    <>
      {entries.map((x) => (
        <option key={x.id} value={x.id}>
          {x.isActive ? x.name : `${x.name} (inactive)`}
        </option>
      ))}
    </>
  )
}

/** Status, class, lift, battery and the people responsible, with the date they take effect. */
export function AssignmentFields({ idPrefix, value, onChange, keep, error }: Props) {
  const statuses = useStatuses()
  const classes = useClasses()
  const liftTypes = useLiftTypes()
  const batteries = useBatteries()
  const areaOffices = useListItems(listKinds.areaOffice)
  const superintendents = useListItems(listKinds.superintendent)
  const foremen = useListItems(listKinds.foreman)
  const engineers = useListItems(listKinds.engineer)
  const routes = useListItems(listKinds.route)

  const set = (part: Partial<AssignmentForm>) => onChange({ ...value, ...part })
  const id = (name: string) => `${idPrefix}-${name}`

  return (
    <div className="grid gap-4 sm:grid-cols-2">
      <TextField
        id={id('effective-date')}
        label="Effective date"
        type="date"
        required
        max={todayIso()}
        value={value.effectiveDate}
        onChange={(effectiveDate) => set({ effectiveDate })}
        error={error}
        field="effectiveDate"
      />
      <SelectField id={id('status')} label="Status" required empty="Choose a status" value={value.statusId} onChange={(statusId) => set({ statusId })}>
        <Options entries={offered(statuses.data, keep?.statusId)} />
      </SelectField>
      <SelectField id={id('class')} label="Class" empty="None" value={value.classId} onChange={(classId) => set({ classId })}>
        <Options entries={offered(classes.data, keep?.classId)} />
      </SelectField>
      <SelectField id={id('lift')} label="Lift type" empty="None" value={value.liftTypeId} onChange={(liftTypeId) => set({ liftTypeId })}>
        <Options entries={offered(liftTypes.data, keep?.liftTypeId)} />
      </SelectField>
      <SelectField id={id('battery')} label="Battery" empty="None" value={value.batteryId} onChange={(batteryId) => set({ batteryId })}>
        <Options entries={offered(batteries.data, keep?.batteryId)} />
      </SelectField>
      <SelectField id={id('route')} label="Route" empty="None" value={value.routeId} onChange={(routeId) => set({ routeId })}>
        <Options entries={offered(routes.data, keep?.routeId)} />
      </SelectField>
      <SelectField id={id('foreman')} label="Foreman" empty="None" value={value.foremanId} onChange={(foremanId) => set({ foremanId })}>
        <Options entries={offered(foremen.data, keep?.foremanId)} />
      </SelectField>
      <SelectField id={id('superintendent')} label="Superintendent" empty="None" value={value.superintendentId} onChange={(superintendentId) => set({ superintendentId })}>
        <Options entries={offered(superintendents.data, keep?.superintendentId)} />
      </SelectField>
      <SelectField id={id('engineer')} label="Engineer" empty="None" value={value.engineerId} onChange={(engineerId) => set({ engineerId })}>
        <Options entries={offered(engineers.data, keep?.engineerId)} />
      </SelectField>
      <SelectField id={id('area-office')} label="Area office" empty="None" value={value.areaOfficeId} onChange={(areaOfficeId) => set({ areaOfficeId })}>
        <Options entries={offered(areaOffices.data, keep?.areaOfficeId)} />
      </SelectField>
      <div className="sm:col-span-2">
        <TextField id={id('comments')} label="Comments" maxLength={2000} value={value.comments} onChange={(comments) => set({ comments })} />
      </div>
    </div>
  )
}
