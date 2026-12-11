/**
 * Where oil and gas went, as the tenant's regulator numbers it, as /api/app/disposition-codes serves it:
 *   GET /   POST /   PUT, DELETE /{id}
 * Anyone with Wells may read the list, for pickers; changing it needs Setup.
 */
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { apiFetch } from '@/lib/api/client'

export const dispositionProducts = { oil: 1, gas: 2 } as const
export type DispositionProduct = (typeof dispositionProducts)[keyof typeof dispositionProducts]
export const productLabels: Record<DispositionProduct, string> = { 1: 'Oil', 2: 'Gas' }

export interface DispositionCode {
  id: string
  product: DispositionProduct
  code: string
  name: string
  isActive: boolean
  sortOrder: number
  /** Oil or gas typed in directly on a battery day is reported under this code. One for a product at most. */
  takesDirectEntry: boolean
  /** A meter type or a run ticket disposition has it, so it can be made inactive but not deleted. */
  inUse: boolean
}

export type DispositionCodeFields = Pick<DispositionCode, 'product' | 'code' | 'name' | 'isActive' | 'sortOrder' | 'takesDirectEntry'>

/** A code as it is written beside a name: "1 Truck". */
export const codeLabel = (code: Pick<DispositionCode, 'code' | 'name'>) => `${code.code} ${code.name}`

const base = '/api/app/disposition-codes'
export const dispositionCodesKey = ['disposition-codes'] as const

export function useDispositionCodes(enabled = true) {
  return useQuery({ queryKey: dispositionCodesKey, queryFn: async () => (await apiFetch<{ items: DispositionCode[] }>(base)).items, enabled })
}

/** A change to the codes alters every picker and the month's statement. */
function useCodesMutation<TInput>(mutationFn: (input: TInput) => Promise<unknown>) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn,
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: dispositionCodesKey })
      await queryClient.invalidateQueries({ queryKey: ['regulatory'] })
    },
  })
}

export function useSaveDispositionCode() {
  return useCodesMutation(({ id, ...input }: DispositionCodeFields & { id?: string }) =>
    id ? apiFetch<DispositionCode>(`${base}/${id}`, { method: 'PUT', body: input }) : apiFetch<DispositionCode>(base, { method: 'POST', body: input }),
  )
}

export function useDeleteDispositionCode() {
  return useCodesMutation((id: string) => apiFetch(`${base}/${id}`, { method: 'DELETE' }))
}
