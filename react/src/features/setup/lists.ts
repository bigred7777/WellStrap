import { listKinds, type CodedList, type ListKind } from './api'

/** One of the ten lists a tenant manages, as the setup screen shows it. */
export interface ListDefinition {
  key: string
  label: string
  /** What one entry is called, for buttons and titles. */
  singular: string
  /** Set for the three lists whose entries carry a code. */
  coded?: CodedList
  /** Set for the seven name-only lists. */
  kind?: ListKind
}

export const listDefinitions: ListDefinition[] = [
  { key: 'status', label: 'Statuses', singular: 'status', coded: 'status' },
  { key: 'class', label: 'Classes', singular: 'class', coded: 'class' },
  { key: 'lift-type', label: 'Lift types', singular: 'lift type', coded: 'lift-type' },
  { key: 'field', label: 'Fields', singular: 'field', kind: listKinds.field },
  { key: 'area-office', label: 'Area offices', singular: 'area office', kind: listKinds.areaOffice },
  { key: 'superintendent', label: 'Superintendents', singular: 'superintendent', kind: listKinds.superintendent },
  { key: 'foreman', label: 'Foremen', singular: 'foreman', kind: listKinds.foreman },
  { key: 'engineer', label: 'Engineers', singular: 'engineer', kind: listKinds.engineer },
  { key: 'route', label: 'Routes', singular: 'route', kind: listKinds.route },
  { key: 'well-group', label: 'Well groups', singular: 'well group', kind: listKinds.wellGroup },
]
