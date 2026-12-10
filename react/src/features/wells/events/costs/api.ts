import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { apiFetch } from '@/lib/api/client'

/*
 * Job costs, as listed by the site's Swagger page. Nothing here answers without the Job costs
 * permission, so none of it is asked for without it.
 *   GET    /api/app/job-costs/{eventId}                    the event's AFE, lines and totals
 *   GET    /api/app/job-costs/{wellId}/for-well            the total of each of the well's events that has costs
 *   POST   /api/app/job-costs/{eventId}/cost/{dayId}       a line on a day of the event's log
 *   PUT, DELETE /api/app/job-costs/{eventId}/cost/{costId}
 *   POST   /api/app/job-costs/{eventId}/copy-day?dayId=&fromDayId=
 *   POST   /api/app/job-costs/{eventId}/set-afe
 * Every change answers with the event's costs as they now are.
 */
const base = '/api/app/job-costs'

export const expenseClasses = { leaseOperating: 1, workover: 2, capital: 3 } as const
export type ExpenseClass = (typeof expenseClasses)[keyof typeof expenseClasses]
export const expenseClassLabels: Record<ExpenseClass, string> = { 1: 'Lease operating expense', 2: 'Workover', 3: 'Capital' }

export interface CostLine {
  id: string
  expenseItemId: string
  expenseItemName: string
  expenseItemCode: string | null
  /** Dollars and cents; negative for a credit. */
  amount: number
  serviceCompanyId: string | null
  serviceCompanyName: string | null
  comment: string | null
}

export interface CostDay {
  dayId: string
  workDate: string
  hours: number | null
  total: number
  lines: CostLine[]
}

export interface EventCosts {
  eventId: string
  afeNumber: string | null
  afeAmount: number | null
  spent: number
  /** Negative when over. Null without an AFE amount. */
  remaining: number | null
  percentSpent: number | null
  days: CostDay[]
  byExpenseItem: { name: string; code: string | null; amount: number }[]
  /** Set when another event the user can see carries the same AFE number. */
  sharedAfe: { eventCount: number; spent: number; budget: number | null; ofVisibleOnly: boolean } | null
}

export interface EventCostTotal {
  eventId: string
  total: number
  lineCount: number
}

export type CostFields = Pick<CostLine, 'expenseItemId' | 'amount' | 'serviceCompanyId' | 'comment'>

const costsKey = ['job-costs'] as const

export function useEventCosts(eventId: string, enabled = true) {
  return useQuery({ queryKey: [...costsKey, 'event', eventId], queryFn: () => apiFetch<EventCosts>(`${base}/${eventId}`), enabled, retry: false })
}

export function useWellCostTotals(wellId: string, enabled = true) {
  return useQuery({
    queryKey: [...costsKey, 'well', wellId],
    queryFn: async () => (await apiFetch<{ items: EventCostTotal[] }>(`${base}/${wellId}/for-well`)).items,
    enabled,
  })
}

/** A change to costs changes the event's card, the well's list and any report on screen. */
function useCostMutation<TInput>(mutationFn: (input: TInput) => Promise<EventCosts>) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn,
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: costsKey })
      await queryClient.invalidateQueries({ queryKey: ['well-events'] })
      await queryClient.invalidateQueries({ queryKey: ['reports'] })
    },
  })
}

/** Adds a line to a day, or changes one. */
export const useSaveCost = (eventId: string, dayId: string) =>
  useCostMutation(({ id, ...input }: CostFields & { id?: string }) =>
    id
      ? apiFetch<EventCosts>(`${base}/${eventId}/cost/${id}`, { method: 'PUT', body: input })
      : apiFetch<EventCosts>(`${base}/${eventId}/cost/${dayId}`, { method: 'POST', body: input }),
  )

export const useDeleteCost = (eventId: string) =>
  useCostMutation((costId: string) => apiFetch<EventCosts>(`${base}/${eventId}/cost/${costId}`, { method: 'DELETE' }))

export const useCopyDay = (eventId: string, dayId: string) =>
  useCostMutation((fromDayId: string) => apiFetch<EventCosts>(`${base}/${eventId}/copy-day?dayId=${dayId}&fromDayId=${fromDayId}`, { method: 'POST' }))

export const useSetAfe = (eventId: string) =>
  useCostMutation((input: { afeNumber: string | null; afeAmount: number | null }) =>
    apiFetch<EventCosts>(`${base}/${eventId}/set-afe`, { method: 'POST', body: input }),
  )
