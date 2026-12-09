import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { apiFetch } from '@/lib/api/client'

/*
 * WellStrap's well test API, as listed by the site's Swagger page. {id} is a well, a completion or
 * a battery, as each line says:
 *   GET    /api/app/well-tests/{wellId}/for-well
 *   POST   /api/app/well-tests/{completionId}/save
 *   DELETE /api/app/well-tests/{completionId}?Date=
 *   GET    /api/app/well-tests/batteries
 *   GET    /api/app/well-tests/{batteryId}/sheet?Date=
 *   POST   /api/app/well-tests/{batteryId}/save-sheet
 */

/** A completion as entry screens name it. */
export interface EntryCompletion {
  completionId: string
  wellId: string
  /** Lease and well number, then " · " and the completion when the well has more than one. */
  name: string
  /** Whether the completion's class today suits the entry. */
  isOffered: boolean
}

export interface WellTest {
  id: string
  completionId: string
  completionName: string
  date: string
  /** Set when the test was entered as volumes over hours. */
  testHours: number | null
  oilVolume: number | null
  waterVolume: number | null
  gasVolume: number | null
  gasInjected: number | null
  oilRate: number
  waterRate: number
  gasRate: number
  useForAllocation: boolean
  tubingPressure: number | null
  casingPressure: number | null
  linePressure: number | null
  choke: string | null
  strokesPerMinute: number | null
  strokeLength: number | null
  comments: string | null
  canChange: boolean
}

export interface WellTests {
  completions: EntryCompletion[]
  tests: WellTest[]
  canEnter: boolean
}

/** A test as typed. With hours, oil, water and gas are what was measured; without, the daily rates. */
export interface SaveWellTest {
  date: string
  testHours: number | null
  oil: number | null
  water: number | null
  gas: number | null
  gasInjected: number | null
  useForAllocation: boolean
  tubingPressure: number | null
  casingPressure: number | null
  linePressure: number | null
  choke: string | null
  strokesPerMinute: number | null
  strokeLength: number | null
  comments: string | null
}

export const testsKey = ['well-tests'] as const
const wellKey = (wellId: string) => [...testsKey, 'well', wellId] as const

/** The part of a completion's name that tells it from the well's other completions. */
export function completionPart(name: string): string {
  const at = name.indexOf(' · ')
  return at < 0 ? name : name.slice(at + 3)
}

export function useWellTests(wellId: string) {
  return useQuery({ queryKey: wellKey(wellId), queryFn: () => apiFetch<WellTests>(`/api/app/well-tests/${wellId}/for-well`) })
}

export function useSaveWellTest() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ completionId, ...input }: SaveWellTest & { completionId: string }) =>
      apiFetch<WellTest>(`/api/app/well-tests/${completionId}/save`, { method: 'POST', body: input }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: testsKey }),
  })
}

export function useDeleteWellTest() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ completionId, date }: { completionId: string; date: string }) =>
      apiFetch(`/api/app/well-tests/${completionId}?Date=${date}`, { method: 'DELETE' }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: testsKey }),
  })
}
