import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { apiFetch } from '@/lib/api/client'

/*
 * WellStrap's production API, as listed by the site's Swagger page. {id} is a battery or a well, as
 * each line says. A month is written 2026-12.
 *   GET  /api/app/production/month?Month=
 *   GET  /api/app/production/{batteryId}/battery-month?Month=
 *   GET  /api/app/production/{wellId}/for-well
 *   GET  /api/app/production/{wellId}/well-month?Month=
 *   POST /api/app/production/{batteryId}/recalculate
 */

/** Whether a battery's production of one product was shared among its wells on a day, or why not. The numbers are the server's. */
export const allocationStatus = { allocated: 1, notGauged: 2, noTest: 3, noProducingWell: 4 } as const
export type AllocationStatus = (typeof allocationStatus)[keyof typeof allocationStatus]

export interface BatteryMonthSummary {
  id: string
  name: string
  routeId: string | null
  routeName: string | null
  /** Completions taking part on the battery's last gauged day of the month. */
  wells: number
  oil: number
  water: number
  gas: number
  daysGauged: number
  /** Of those, the days on which oil, water or gas could not be shared among the wells. */
  daysNotAllocated: number
}

export interface ProductionMonth {
  month: string
  /** The days of the month that have come. */
  days: number
  /** By route, then name. */
  batteries: BatteryMonthSummary[]
}

export interface BatteryDay {
  date: string
  oil: number
  water: number
  gas: number
  oilStatus: AllocationStatus
  waterStatus: AllocationStatus
  gasStatus: AllocationStatus
  participants: number
  producing: number
  lackingTest: number
  /** The sum of the rates the wells shared by; null when the product was not shared by rates. */
  oilTestTotal: number | null
  waterTestTotal: number | null
  gasTestTotal: number | null
}

/** What a completion was allocated on a day. A volume is null when that product was not allocated. */
export interface WellVolumes {
  date: string
  completionId: string
  oil: number | null
  water: number | null
  gas: number | null
  /** How much of the day the well was down, from its events. Zero when it was not. */
  hoursDown: number
}

export interface BatteryMonthWell {
  completionId: string
  wellId: string | null
  name: string
  statusName: string | null
  isProducing: boolean
  testDate: string | null
  testOilRate: number | null
  testWaterRate: number | null
  testGasRate: number | null
  oilShare: number | null
  /** The days it took part; a day it was elsewhere is absent. */
  days: WellVolumes[]
}

export interface BatteryMonth {
  batteryId: string
  batteryName: string
  routeName: string | null
  month: string
  days: number
  closedThrough: string | null
  canRecalculate: boolean
  batteryDays: BatteryDay[]
  wells: BatteryMonthWell[]
}

export interface WellMonth {
  month: string
  completionId: string
  batteryNames: string[]
  oil: number
  water: number
  gas: number
  days: number
  daysAllocated: number
  daysProducing: number
}

export interface WellProduction {
  completions: { completionId: string; name: string }[]
  /** Newest first, then by completion. */
  months: WellMonth[]
  /** The last ninety days, oldest first. */
  recent: WellVolumes[]
}

export interface WellDay extends WellVolumes {
  batteryId: string
  batteryName: string
  oilShare: number | null
  oilStatus: AllocationStatus
  waterStatus: AllocationStatus
  gasStatus: AllocationStatus
  testDate: string | null
  testOilRate: number | null
  testWaterRate: number | null
  testGasRate: number | null
  isProducing: boolean
}

export const productionKey = ['production'] as const

export function useProductionMonth(month: string) {
  return useQuery({
    queryKey: [...productionKey, 'month', month],
    queryFn: () => apiFetch<ProductionMonth>(`/api/app/production/month?Month=${month}`),
  })
}

const batteryMonthKey = (batteryId: string, month: string) => [...productionKey, 'battery', batteryId, month] as const

export function useBatteryMonth(batteryId: string, month: string) {
  return useQuery({
    queryKey: batteryMonthKey(batteryId, month),
    queryFn: () => apiFetch<BatteryMonth>(`/api/app/production/${batteryId}/battery-month?Month=${month}`),
  })
}

export function useWellProduction(wellId: string) {
  return useQuery({
    queryKey: [...productionKey, 'well', wellId],
    queryFn: () => apiFetch<WellProduction>(`/api/app/production/${wellId}/for-well`),
  })
}

export function useWellMonth(wellId: string, month: string | null) {
  return useQuery({
    queryKey: [...productionKey, 'well', wellId, month],
    queryFn: async () => (await apiFetch<{ items: WellDay[] }>(`/api/app/production/${wellId}/well-month?Month=${month}`)).items,
    enabled: month !== null,
  })
}

/** Has a battery's month allocated again. The answer is the month as it then is. */
export function useRecalculateMonth(batteryId: string, month: string) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (includeClosed: boolean) =>
      apiFetch<BatteryMonth>(`/api/app/production/${batteryId}/recalculate`, { method: 'POST', body: { month, includeClosed } }),
    onSuccess: async (result) => {
      queryClient.setQueryData(batteryMonthKey(batteryId, month), result)
      // The month list and the wells' tabs show these days too; this month itself was just answered.
      await queryClient.invalidateQueries({
        queryKey: productionKey,
        predicate: (query) => !(query.queryKey[1] === 'battery' && query.queryKey[2] === batteryId && query.queryKey[3] === month),
      })
    },
  })
}
