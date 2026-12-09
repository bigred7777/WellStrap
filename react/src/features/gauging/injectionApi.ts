import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { apiFetch } from '@/lib/api/client'
import type { EntryCompletion } from './testsApi'

/*
 * WellStrap's injection API, as listed by the site's Swagger page:
 *   GET    /api/app/injection/{wellId}/for-well
 *   POST   /api/app/injection/{completionId}/save
 *   DELETE /api/app/injection/{completionId}?Product=&Date=
 *   GET    /api/app/injection/sheet?Date=
 *   POST   /api/app/injection/save-sheet
 */

/** What is injected. The numbers are the server's. Each product of a completion is a meter of its own. */
export const injectionProducts = { water: 1, gas: 2, carbonDioxide: 3, other: 4 } as const
export type InjectionProduct = (typeof injectionProducts)[keyof typeof injectionProducts]
export const injectionProductLabels: Record<InjectionProduct, string> = { 1: 'Water', 2: 'Gas', 3: 'CO2', 4: 'Other' }

/** Water and other fluids are counted in barrels; gas and CO2 in MCF. */
export const injectionUnit = (product: InjectionProduct) => (product === 2 || product === 3 ? 'MCF' : 'bbl')

/** One day of one injection meter: what was read, if it was, and what went in. */
export interface InjectionDay {
  completionId: string
  completionName: string
  product: InjectionProduct
  date: string
  /** Null on a day that was not read and only carries its share of a gap. */
  reading: number | null
  adjustment: number | null
  tubingPressure: number | null
  casingPressure: number | null
  comments: string | null
  volume: number | null
  isEstimated: boolean
  canChange: boolean
}

export interface WellInjection {
  completions: EntryCompletion[]
  /** Newest first. */
  days: InjectionDay[]
  canEnter: boolean
}

export interface SaveInjectionReading {
  product: InjectionProduct
  date: string
  reading: number | null
  adjustment: number
  tubingPressure: number | null
  casingPressure: number | null
  comments: string | null
}

export const injectionKey = ['injection'] as const
const wellKey = (wellId: string) => [...injectionKey, 'well', wellId] as const

export function useWellInjection(wellId: string, enabled = true) {
  return useQuery({
    queryKey: wellKey(wellId),
    queryFn: () => apiFetch<WellInjection>(`/api/app/injection/${wellId}/for-well`),
    enabled,
  })
}

export function useSaveInjectionReading() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ completionId, ...input }: SaveInjectionReading & { completionId: string }) =>
      apiFetch<InjectionDay>(`/api/app/injection/${completionId}/save`, { method: 'POST', body: input }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: injectionKey }),
  })
}

export function useDeleteInjectionReading() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ completionId, product, date }: { completionId: string; product: InjectionProduct; date: string }) =>
      apiFetch(`/api/app/injection/${completionId}?Product=${product}&Date=${date}`, { method: 'DELETE' }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: injectionKey }),
  })
}

/** One meter on the day's injection sheet. */
export interface InjectionSheetRow {
  completionId: string
  wellId: string
  name: string
  product: InjectionProduct
  routeId: string | null
  routeName: string | null
  /** Set when the row's day is closed by the battery the completion flows to. */
  closedThrough: string | null
  canChange: boolean
  /** The latest reading before the day. */
  lastDate: string | null
  lastReading: number | null
  reading: number | null
  adjustment: number | null
  tubingPressure: number | null
  casingPressure: number | null
  comments: string | null
  volume: number | null
  isEstimated: boolean
}

export interface InjectionSheet {
  date: string
  /** Whether this user may enter readings at all. */
  canEnter: boolean
  version: string
  /** By route, then well, then product. */
  rows: InjectionSheetRow[]
}

export interface SaveInjectionRow extends Partial<Omit<SaveInjectionReading, 'date' | 'product'>> {
  completionId: string
  product: InjectionProduct
  remove?: boolean
}

export interface SaveInjectionSheet {
  date: string
  version: string
  /** Only the rows that changed. */
  rows: SaveInjectionRow[]
}

const sheetKey = (date: string) => [...injectionKey, 'sheet', date] as const

export function useInjectionSheet(date: string) {
  return useQuery({
    queryKey: sheetKey(date),
    queryFn: () => apiFetch<InjectionSheet>(`/api/app/injection/sheet?Date=${date}`),
    // What is on screen is being typed over; it is read again when asked, not behind the user's back.
    refetchOnWindowFocus: false,
    staleTime: Infinity,
  })
}

/** Saves what changed. The answer is the sheet as it now is, which replaces the one on screen. */
export function useSaveInjectionSheet(date: string) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (input: SaveInjectionSheet) => apiFetch<InjectionSheet>('/api/app/injection/save-sheet', { method: 'POST', body: input }),
    onSuccess: async (sheet) => {
      queryClient.setQueryData(sheetKey(date), sheet)
      // Later days measure from this day's readings, and the wells' tabs show them.
      await queryClient.invalidateQueries({
        queryKey: injectionKey,
        predicate: (query) => !(query.queryKey[1] === 'sheet' && query.queryKey[2] === date),
      })
    },
  })
}
