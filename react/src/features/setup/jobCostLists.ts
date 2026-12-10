/**
 * The two lists that job costs choose from, as /api/app/job-cost-lists serves them:
 *   GET /expense-items?includeInactive=   POST /expense-item   PUT, DELETE /{id}/expense-item
 *   GET /service-companies?includeInactive=   POST /service-company   PUT, DELETE /{id}/service-company
 * Anyone with Wells may read them, for pickers; changing them needs Setup.
 */
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { apiFetch } from '@/lib/api/client'

/** What a cost was for, with the accounting code it is booked to when the tenant keeps one. */
export interface ExpenseItem {
  id: string
  name: string
  code: string | null
  isActive: boolean
  sortOrder: number
  /** How a drilling job groups this item's costs: 1 to 4, or none. */
  drillingClass?: number | null
}

/** Who did the work or sold the part. */
export interface ServiceCompany {
  id: string
  name: string
  shortName: string | null
  vendorNumber: string | null
  phone: string | null
  isActive: boolean
}

type Saved<T> = Omit<T, 'id'> & { id?: string }

const base = '/api/app/job-cost-lists'
const key = ['job-cost-lists'] as const

async function items<T>(path: string): Promise<T[]> {
  return (await apiFetch<{ items: T[] }>(path)).items
}

/** A change to either list alters every picker and every cost that names an entry. */
function useListMutation<TInput>(mutationFn: (input: TInput) => Promise<unknown>) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn,
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: key })
      await queryClient.invalidateQueries({ queryKey: ['job-costs'] })
    },
  })
}

function save<T>(one: string) {
  return ({ id, ...input }: Saved<T>) =>
    id ? apiFetch<T>(`${base}/${id}/${one}`, { method: 'PUT', body: input }) : apiFetch<T>(`${base}/${one}`, { method: 'POST', body: input })
}

export function useExpenseItems(includeInactive = false) {
  return useQuery({
    queryKey: [...key, 'expense-items', includeInactive],
    queryFn: () => items<ExpenseItem>(`${base}/expense-items?includeInactive=${includeInactive}`),
  })
}

export function useSaveExpenseItem() {
  return useListMutation(save<ExpenseItem>('expense-item'))
}

export function useDeleteExpenseItem() {
  return useListMutation((id: string) => apiFetch(`${base}/${id}/expense-item`, { method: 'DELETE' }))
}

export function useServiceCompanies(includeInactive = false) {
  return useQuery({
    queryKey: [...key, 'service-companies', includeInactive],
    queryFn: () => items<ServiceCompany>(`${base}/service-companies?includeInactive=${includeInactive}`),
  })
}

export function useSaveServiceCompany() {
  return useListMutation(save<ServiceCompany>('service-company'))
}

export function useDeleteServiceCompany() {
  return useListMutation((id: string) => apiFetch(`${base}/${id}/service-company`, { method: 'DELETE' }))
}
