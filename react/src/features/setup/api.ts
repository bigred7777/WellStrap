import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { apiFetch } from '@/lib/api/client'

/*
 * WellStrap's setup API, as listed by the site's Swagger page:
 *   GET /api/app/operators             POST /api/app/operators
 *   PUT /api/app/operators/{id}        DELETE /api/app/operators/{id}
 *   GET /api/app/leases?operatorId=    POST, PUT /{id}, DELETE /{id} as above
 *   GET /api/app/batteries?includeInactive=   POST, PUT /{id}, DELETE /{id} as above
 *   GET /api/app/lists/items?kind=&includeInactive=
 *   POST /api/app/lists/item           PUT, DELETE /api/app/lists/{id}/item
 *   GET /api/app/lists/statuses        POST /api/app/lists/status       PUT, DELETE /api/app/lists/{id}/status
 *   GET /api/app/lists/classes         POST /api/app/lists/class        PUT, DELETE /api/app/lists/{id}/class
 *   GET /api/app/lists/lift-types      POST /api/app/lists/lift-type    PUT, DELETE /api/app/lists/{id}/lift-type
 */

export interface Operator {
  id: string
  name: string
  leaseIdLabel: string | null
  wellIdLabel: string | null
  auxId1Label: string | null
  auxId2Label: string | null
  isActive: boolean
}

export interface Lease {
  id: string
  operatorId: string
  operatorName: string
  name: string
  officialName: string | null
  regulatoryId: string | null
  companyLeaseId: string | null
  comments: string | null
  wellCount: number
}

export interface Battery {
  id: string
  operatorId: string
  operatorName: string
  name: string
  isActive: boolean
}

/** The name-only lists. The numbers are the server's. */
export const listKinds = {
  field: 1,
  areaOffice: 2,
  superintendent: 3,
  foreman: 4,
  engineer: 5,
  route: 6,
  wellGroup: 7,
} as const

export type ListKind = (typeof listKinds)[keyof typeof listKinds]

export interface ListItem {
  id: string
  kind: ListKind
  name: string
  isActive: boolean
  sortOrder: number
}

export interface CodedEntry {
  id: string
  code: string
  name: string
  isActive: boolean
  sortOrder: number
}

export interface CompletionStatus extends CodedEntry {
  isProducing: boolean
  includeInAllocation: boolean
  injectionReportingRequired: boolean
}

export interface CompletionClass extends CodedEntry {
  isProducing: boolean
  isInjection: boolean
}

export type LiftType = CodedEntry

/** The three lists whose entries carry a code. */
export type CodedList = 'status' | 'class' | 'lift-type'

const codedPlural: Record<CodedList, string> = { status: 'statuses', class: 'classes', 'lift-type': 'lift-types' }

type Saved<T> = Omit<T, 'id'> & { id?: string }

const setupKey = ['setup'] as const

async function items<T>(path: string): Promise<T[]> {
  return (await apiFetch<{ items: T[] }>(path)).items
}

/** Every change on a setup screen can alter what other screens show, so all of them are read again. */
function useSetupMutation<TInput>(mutationFn: (input: TInput) => Promise<unknown>) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn,
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: setupKey })
      await queryClient.invalidateQueries({ queryKey: ['wells'] })
    },
  })
}

function save<T>(base: string, suffix = '') {
  return ({ id, ...input }: Saved<T>) =>
    id
      ? apiFetch<T>(`${base}/${id}${suffix}`, { method: 'PUT', body: input })
      : apiFetch<T>(`${base}${suffix}`, { method: 'POST', body: input })
}

// Operators

export function useOperators() {
  return useQuery({ queryKey: [...setupKey, 'operators'], queryFn: () => items<Operator>('/api/app/operators') })
}

export function useSaveOperator() {
  return useSetupMutation(save<Operator>('/api/app/operators'))
}

export function useDeleteOperator() {
  return useSetupMutation((id: string) => apiFetch(`/api/app/operators/${id}`, { method: 'DELETE' }))
}

// Leases

export function useLeases(operatorId?: string) {
  return useQuery({
    queryKey: [...setupKey, 'leases', operatorId ?? 'all'],
    queryFn: () => items<Lease>(operatorId ? `/api/app/leases?operatorId=${operatorId}` : '/api/app/leases'),
  })
}

export function useSaveLease() {
  return useSetupMutation(save<Omit<Lease, 'operatorName' | 'wellCount'>>('/api/app/leases'))
}

export function useDeleteLease() {
  return useSetupMutation((id: string) => apiFetch(`/api/app/leases/${id}`, { method: 'DELETE' }))
}

// Batteries (always read with the inactive ones; screens decide what to show)

export function useBatteries() {
  return useQuery({
    queryKey: [...setupKey, 'batteries'],
    queryFn: () => items<Battery>('/api/app/batteries?includeInactive=true'),
  })
}

export function useSaveBattery() {
  return useSetupMutation(save<Omit<Battery, 'operatorName'>>('/api/app/batteries'))
}

export function useDeleteBattery() {
  return useSetupMutation((id: string) => apiFetch(`/api/app/batteries/${id}`, { method: 'DELETE' }))
}

// Lists (always read with the inactive entries; screens decide what to show)

export function useListItems(kind: ListKind, enabled = true) {
  return useQuery({
    queryKey: [...setupKey, 'items', kind],
    queryFn: () => items<ListItem>(`/api/app/lists/items?kind=${kind}&includeInactive=true`),
    enabled,
  })
}

export function useSaveListItem() {
  return useSetupMutation(({ id, ...input }: Saved<ListItem>) =>
    id
      ? apiFetch<ListItem>(`/api/app/lists/${id}/item`, { method: 'PUT', body: input })
      : apiFetch<ListItem>('/api/app/lists/item', { method: 'POST', body: input }),
  )
}

export function useDeleteListItem() {
  return useSetupMutation((id: string) => apiFetch(`/api/app/lists/${id}/item`, { method: 'DELETE' }))
}

function useCoded<T extends CodedEntry>(list: CodedList, enabled = true) {
  return useQuery({
    queryKey: [...setupKey, list],
    queryFn: () => items<T>(`/api/app/lists/${codedPlural[list]}?includeInactive=true`),
    enabled,
  })
}

export const useStatuses = (enabled = true) => useCoded<CompletionStatus>('status', enabled)
export const useClasses = (enabled = true) => useCoded<CompletionClass>('class', enabled)
export const useLiftTypes = (enabled = true) => useCoded<LiftType>('lift-type', enabled)

export function useSaveCodedEntry(list: CodedList) {
  return useSetupMutation(({ id, ...input }: Saved<CompletionStatus> | Saved<CompletionClass> | Saved<LiftType>) =>
    id
      ? apiFetch(`/api/app/lists/${id}/${list}`, { method: 'PUT', body: input })
      : apiFetch(`/api/app/lists/${list}`, { method: 'POST', body: input }),
  )
}

export function useDeleteCodedEntry(list: CodedList) {
  return useSetupMutation((id: string) => apiFetch(`/api/app/lists/${id}/${list}`, { method: 'DELETE' }))
}

/**
 * The entries to offer in a form: the active ones, plus the one already chosen
 * even if it has since been made inactive, so saving does not silently drop it.
 */
export function offered<T extends { id: string; isActive: boolean }>(all: T[] | undefined, chosenId?: string | null): T[] {
  return (all ?? []).filter((x) => x.isActive || x.id === chosenId)
}
