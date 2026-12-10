/**
 * Partners, as /api/app/partners serves them:
 *   GET ?includeInactive=   POST   PUT, DELETE /{id}                      the tenant's list (Setup to change)
 *   GET /{wellId}/for-well   POST /{wellId}/to-well
 *   PUT /{wellId}/in-well/{wellPartnerId}   DELETE /{wellId}/from-well/{wellPartnerId}   a well's partners (Edit wells to change)
 * Anyone with Wells may read both.
 */
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { apiFetch } from '@/lib/api/client'

/** A company or person that owns a share of some of the tenant's wells. */
export interface Partner {
  id: string
  name: string
  contact: string | null
  phone: string | null
  email: string | null
  address: string | null
  notes: string | null
  isActive: boolean
  /** How many wells the partner is in, of those the user may see. */
  wellCount: number
}

export type PartnerFields = Omit<Partner, 'id' | 'wellCount'>

export interface WellPartner {
  id: string
  partnerId: string
  partnerName: string
  partnerIsActive: boolean
  /** A fraction from 0 to 1. */
  workingInterest: number | null
  comment: string | null
}

export interface WellPartners {
  items: WellPartner[]
  /** The sum of the interests entered, as a fraction; null when none is. */
  totalWorkingInterest: number | null
  /** The interests add up to more than the whole well. */
  isOver: boolean
}

export type WellPartnerFields = Pick<WellPartner, 'partnerId' | 'workingInterest' | 'comment'>

const base = '/api/app/partners'
const key = ['partners'] as const

function usePartnerMutation<TInput, TResult>(mutationFn: (input: TInput) => Promise<TResult>) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn,
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: key })
      await queryClient.invalidateQueries({ queryKey: ['reports'] })
    },
  })
}

export function usePartners(includeInactive = false) {
  return useQuery({
    queryKey: [...key, 'list', includeInactive],
    queryFn: async () => (await apiFetch<{ items: Partner[] }>(`${base}?includeInactive=${includeInactive}`)).items,
  })
}

export const useSavePartner = () =>
  usePartnerMutation(({ id, ...input }: PartnerFields & { id?: string }) =>
    id ? apiFetch<Partner>(`${base}/${id}`, { method: 'PUT', body: input }) : apiFetch<Partner>(base, { method: 'POST', body: input }),
  )

export const useDeletePartner = () => usePartnerMutation((id: string) => apiFetch(`${base}/${id}`, { method: 'DELETE' }))

export function useWellPartners(wellId: string) {
  return useQuery({ queryKey: [...key, 'well', wellId], queryFn: () => apiFetch<WellPartners>(`${base}/${wellId}/for-well`) })
}

/** Adds a partner to the well, or changes its line there. */
export const useSaveWellPartner = (wellId: string) =>
  usePartnerMutation(({ id, ...input }: WellPartnerFields & { id?: string }) =>
    id
      ? apiFetch<WellPartners>(`${base}/${wellId}/in-well/${id}`, { method: 'PUT', body: input })
      : apiFetch<WellPartners>(`${base}/${wellId}/to-well`, { method: 'POST', body: input }),
  )

export const useRemoveWellPartner = (wellId: string) =>
  usePartnerMutation((id: string) => apiFetch<WellPartners>(`${base}/${wellId}/from-well/${id}`, { method: 'DELETE' }))

/** A fraction as a percentage with no more decimals than it needs: 0.625 is "62.5%", 1 is "100%". */
export function percent(fraction: number): string {
  return `${(fraction * 100).toLocaleString('en-US', { maximumFractionDigits: 4 })}%`
}
