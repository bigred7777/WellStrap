/**
 * The list a time-log line's operation comes from, as /api/app/drilling-operations serves it:
 *   GET /   POST /   PUT, DELETE /{id}
 * Anyone with Wells may read it, for the picker; changing it needs Setup.
 */
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { apiFetch } from '@/lib/api/client'

/** What a rig's hours go on. */
export interface DrillingOperation {
  id: string
  name: string
  code: string | null
  isActive: boolean
  sortOrder: number
  /** On a time-log line, so it can be made inactive but not deleted. */
  inUse: boolean
}

export type DrillingOperationFields = Pick<DrillingOperation, 'name' | 'code' | 'isActive' | 'sortOrder'>

const base = '/api/app/drilling-operations'
const key = ['drilling-operations'] as const

export function useDrillingOperations() {
  return useQuery({ queryKey: key, queryFn: async () => (await apiFetch<{ items: DrillingOperation[] }>(base)).items })
}

/** A change to the list alters every picker and every time log that names an entry. */
function useListMutation<TInput>(mutationFn: (input: TInput) => Promise<unknown>) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn,
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: key })
      await queryClient.invalidateQueries({ queryKey: ['drilling'] })
    },
  })
}

export function useSaveDrillingOperation() {
  return useListMutation(({ id, ...input }: DrillingOperationFields & { id?: string }) =>
    id ? apiFetch<DrillingOperation>(`${base}/${id}`, { method: 'PUT', body: input }) : apiFetch<DrillingOperation>(base, { method: 'POST', body: input }),
  )
}

export function useDeleteDrillingOperation() {
  return useListMutation((id: string) => apiFetch(`${base}/${id}`, { method: 'DELETE' }))
}
