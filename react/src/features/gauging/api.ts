import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { apiFetch } from '@/lib/api/client'
import type { StrapRow } from './math'

/*
 * WellStrap's gauging API, as listed by the site's Swagger page:
 *   GET    /api/app/battery-equipment/{id}
 *   POST   /api/app/battery-equipment/{id}/tank          PUT, DELETE /api/app/battery-equipment/{id}/tank/{tankId}
 *   POST   /api/app/battery-equipment/{id}/save-strap-table/{tankId}
 *   DELETE /api/app/battery-equipment/{id}/strap-table/{strapTableId}
 *   POST   /api/app/battery-equipment/{id}/meter         PUT, DELETE /api/app/battery-equipment/{id}/meter/{meterId}
 *   GET    /api/app/gauging/batteries?Date=&RouteId=&Filter=
 *   GET    /api/app/gauging/{id}/sheet?Date=
 *   POST   /api/app/gauging/{id}/save-sheet
 *   POST   /api/app/gauging/{id}/close
 *   POST   /api/app/gauging/{id}/recalculate
 */

/** What a tank holds. The numbers are the server's. */
export const tankProducts = { oil: 1, water: 2, other: 3 } as const
export type TankProduct = (typeof tankProducts)[keyof typeof tankProducts]
export const tankProductLabels: Record<TankProduct, string> = { 1: 'Oil', 2: 'Water', 3: 'Other' }

/** What a meter measures. */
export const meterProducts = { oil: 1, water: 2, gas: 3, other: 4 } as const
export type MeterProduct = (typeof meterProducts)[keyof typeof meterProducts]
export const meterProductLabels: Record<MeterProduct, string> = { 1: 'Oil', 2: 'Water', 3: 'Gas', 4: 'Other' }

/** Whether a meter's volume is added to the battery's production, taken from it, or neither. */
export const meterCounts = { counted: 1, deducted: 2, notCounted: 3 } as const
export type MeterCounts = (typeof meterCounts)[keyof typeof meterCounts]
export const meterCountsLabels: Record<MeterCounts, string> = { 1: 'Counted', 2: 'Deducted', 3: 'Not counted' }

/** How far a battery's entries for a day have got. */
export const dayStates = { notStarted: 0, partial: 1, done: 2 } as const
export type DayState = (typeof dayStates)[keyof typeof dayStates]

export interface StrapTable {
  id: string
  effectiveDate: string
  rows: StrapRow[]
}

export interface Tank {
  id: string
  name: string
  product: TankProduct
  nominalCapacity: number | null
  barrelsPerInch: number
  usesStrapTable: boolean
  isActive: boolean
  sortOrder: number
  comments: string | null
  strapTables: StrapTable[]
}

export type TankInput = Omit<Tank, 'id' | 'strapTables'> & { id?: string }

export interface Meter {
  id: string
  name: string
  product: MeterProduct
  counts: MeterCounts
  meterTypeId: string | null
  meterTypeName: string | null
  isActive: boolean
  sortOrder: number
  comments: string | null
}

export type MeterInput = Omit<Meter, 'id' | 'meterTypeName'> & { id?: string }

export interface BatteryEquipment {
  id: string
  name: string
  operatorId: string
  operatorName: string
  routeId: string | null
  routeName: string | null
  isActive: boolean
  closedThrough: string | null
  latitude: number | null
  longitude: number | null
  comminglePermit: string | null
  comments: string | null
  tanks: Tank[]
  meters: Meter[]
}

export interface BatteryDay {
  id: string
  name: string
  operatorName: string
  routeId: string | null
  routeName: string | null
  state: DayState
  required: number
  entered: number
  ticketCount: number
  hasDirect: boolean
  oil: number | null
  water: number | null
  gas: number | null
  isOilEstimated: boolean
  isWaterEstimated: boolean
  isGasEstimated: boolean
  isClosed: boolean
  closedThrough: string | null
}

export interface SheetTank {
  tankId: string
  name: string
  product: TankProduct
  nominalCapacity: number | null
  barrelsPerInch: number
  isActive: boolean
  strapRows: StrapRow[] | null
  previousDate: string | null
  previousHeight: number | null
  previousVolume: number | null
  previousWaterInOil: number | null
  height: number | null
  waterInOil: number | null
  sealOff: string | null
  sealOn: string | null
  comments: string | null
  volume: number | null
  isEstimated: boolean
}

export interface SheetMeter {
  meterId: string
  name: string
  product: MeterProduct
  counts: MeterCounts
  isActive: boolean
  previousDate: string | null
  previousReading: number | null
  reading: number | null
  adjustment: number | null
  comments: string | null
  volume: number | null
  isEstimated: boolean
}

export interface SheetTicket {
  id: string
  tankId: string
  ticketNumber: string
  openingHeight: number | null
  closingHeight: number | null
  barrels: number | null
  computedBarrels: number
  dispositionId: string | null
  purchaserTransporterId: string | null
  bsAndW: number | null
  gravity: number | null
  temperature: number | null
  sealOff: string | null
  sealOn: string | null
  time: string | null
  comments: string | null
}

export interface SheetDirect {
  oil: number
  water: number
  gas: number
  comments: string | null
}

export interface Production {
  date: string
  oil: number
  water: number
  gas: number
  oilStock: number
  oilPreviousStock: number
  oilMeters: number
  oilTickets: number
  oilDirect: number
  waterStock: number
  waterPreviousStock: number
  waterMeters: number
  waterTickets: number
  waterDirect: number
  gasMeters: number
  gasDirect: number
  isOilEstimated: boolean
  isWaterEstimated: boolean
  isGasEstimated: boolean
}

export interface SheetOption {
  id: string
  name: string
  isActive: boolean
}

export interface Sheet {
  batteryId: string
  batteryName: string
  routeName: string | null
  date: string
  isClosed: boolean
  closedThrough: string | null
  canChange: boolean
  version: string
  tanks: SheetTank[]
  meters: SheetMeter[]
  tickets: SheetTicket[]
  direct: SheetDirect | null
  production: Production | null
  previousProduction: Production | null
  dispositions: SheetOption[]
  purchasersTransporters: SheetOption[]
}

export interface SaveGauge {
  tankId: string
  remove?: boolean
  height?: number | null
  waterInOil?: number
  sealOff?: string | null
  sealOn?: string | null
  comments?: string | null
}

export interface SaveReading {
  meterId: string
  remove?: boolean
  reading?: number | null
  adjustment?: number
  comments?: string | null
}

export interface SaveTicket {
  id?: string
  remove?: boolean
  tankId: string
  ticketNumber?: string
  openingHeight?: number | null
  closingHeight?: number | null
  barrels?: number | null
  dispositionId?: string | null
  purchaserTransporterId?: string | null
  bsAndW?: number | null
  gravity?: number | null
  temperature?: number | null
  sealOff?: string | null
  sealOn?: string | null
  time?: string | null
  comments?: string | null
}

export interface SaveDirect {
  remove?: boolean
  oil?: number
  water?: number
  gas?: number
  comments?: string | null
}

/** What changed on a sheet. Rows that were not touched are left out. */
export interface SaveSheetInput {
  date: string
  version: string
  gauges: SaveGauge[]
  readings: SaveReading[]
  tickets: SaveTicket[]
  direct?: SaveDirect
}

const gaugingKey = ['gauging'] as const
const equipmentKey = (id: string) => ['setup', 'battery-equipment', id] as const

/**
 * A change to equipment or closing alters the equipment page, the battery list and every sheet, so
 * all of them are read again. The answer of an equipment change is the battery as it now is.
 */
function useEquipmentMutation<TInput>(batteryId: string, mutationFn: (input: TInput) => Promise<BatteryEquipment | unknown>) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn,
    onSuccess: async (result) => {
      if (result && typeof result === 'object' && 'tanks' in result) {
        queryClient.setQueryData(equipmentKey(batteryId), result)
      }

      await queryClient.invalidateQueries({ queryKey: ['setup'] })
      await queryClient.invalidateQueries({ queryKey: gaugingKey })
    },
  })
}

// Battery equipment

export function useBatteryEquipment(id: string) {
  return useQuery({
    queryKey: equipmentKey(id),
    queryFn: () => apiFetch<BatteryEquipment>(`/api/app/battery-equipment/${id}`),
  })
}

export function useSaveTank(batteryId: string) {
  const base = `/api/app/battery-equipment/${batteryId}/tank`
  return useEquipmentMutation(batteryId, ({ id, ...input }: TankInput) =>
    id
      ? apiFetch<BatteryEquipment>(`${base}/${id}`, { method: 'PUT', body: input })
      : apiFetch<BatteryEquipment>(base, { method: 'POST', body: input }),
  )
}

export function useDeleteTank(batteryId: string) {
  return useEquipmentMutation(batteryId, (tankId: string) =>
    apiFetch<BatteryEquipment>(`/api/app/battery-equipment/${batteryId}/tank/${tankId}`, { method: 'DELETE' }),
  )
}

export function useSaveStrapTable(batteryId: string, tankId: string) {
  return useEquipmentMutation(batteryId, (input: { effectiveDate: string; rows: StrapRow[] }) =>
    apiFetch<BatteryEquipment>(`/api/app/battery-equipment/${batteryId}/save-strap-table/${tankId}`, { method: 'POST', body: input }),
  )
}

export function useDeleteStrapTable(batteryId: string) {
  return useEquipmentMutation(batteryId, (strapTableId: string) =>
    apiFetch<BatteryEquipment>(`/api/app/battery-equipment/${batteryId}/strap-table/${strapTableId}`, { method: 'DELETE' }),
  )
}

export function useSaveMeter(batteryId: string) {
  const base = `/api/app/battery-equipment/${batteryId}/meter`
  return useEquipmentMutation(batteryId, ({ id, ...input }: MeterInput) =>
    id
      ? apiFetch<BatteryEquipment>(`${base}/${id}`, { method: 'PUT', body: input })
      : apiFetch<BatteryEquipment>(base, { method: 'POST', body: input }),
  )
}

export function useDeleteMeter(batteryId: string) {
  return useEquipmentMutation(batteryId, (meterId: string) =>
    apiFetch<BatteryEquipment>(`/api/app/battery-equipment/${batteryId}/meter/${meterId}`, { method: 'DELETE' }),
  )
}

export function useCloseBattery(batteryId: string) {
  return useEquipmentMutation(batteryId, (closedThrough: string | null) =>
    apiFetch<{ batteryId: string; closedThrough: string | null }>(`/api/app/gauging/${batteryId}/close`, {
      method: 'POST',
      body: { closedThrough },
    }),
  )
}

export function useRecalculateBattery(batteryId: string) {
  return useEquipmentMutation(batteryId, () =>
    apiFetch<{ rowsChanged: number }>(`/api/app/gauging/${batteryId}/recalculate`, { method: 'POST' }),
  )
}

// The battery list and the entry sheet

export function useGaugingBatteries(date: string, routeId?: string, filter?: string) {
  const query = new URLSearchParams({ Date: date })
  if (routeId) {
    query.set('RouteId', routeId)
  }

  if (filter) {
    query.set('Filter', filter)
  }

  return useQuery({
    queryKey: [...gaugingKey, 'batteries', date, routeId ?? '', filter ?? ''],
    queryFn: async () => (await apiFetch<{ items: BatteryDay[] }>(`/api/app/gauging/batteries?${query}`)).items,
  })
}

const sheetKey = (id: string, date: string) => [...gaugingKey, 'sheet', id, date] as const

export function useSheet(id: string, date: string) {
  return useQuery({
    queryKey: sheetKey(id, date),
    queryFn: () => apiFetch<Sheet>(`/api/app/gauging/${id}/sheet?Date=${date}`),
    // What is on screen is being typed over; it is read again when asked, not behind the user's back.
    refetchOnWindowFocus: false,
    staleTime: Infinity,
  })
}

/** Saves what changed. The answer is the sheet as it now is, which replaces the one on screen. */
export function useSaveSheet(id: string, date: string) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (input: SaveSheetInput) => apiFetch<Sheet>(`/api/app/gauging/${id}/save-sheet`, { method: 'POST', body: input }),
    onSuccess: async (sheet) => {
      queryClient.setQueryData(sheetKey(id, date), sheet)
      // The next day's figure starts from this day's stock, and the list shows this day's state.
      await queryClient.invalidateQueries({
        queryKey: gaugingKey,
        predicate: (query) => !(query.queryKey[1] === 'sheet' && query.queryKey[2] === id && query.queryKey[3] === date),
      })
    },
  })
}
