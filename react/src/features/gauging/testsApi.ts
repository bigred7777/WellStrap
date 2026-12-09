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

/** A battery on the well tests view. */
export interface TestBattery {
  id: string
  name: string
  routeName: string | null
  /** Active producing completions flowing to the battery today. */
  wellCount: number
  /** How many of them have a test in the last 35 days. */
  testedRecently: number
  latestTest: string | null
}

export interface TestSheetRow {
  completionId: string
  /** Null when the well is on the battery's sheet but outside the user's own access: named, not opened. */
  wellId: string | null
  name: string
  liftTypeName: string | null
  /** The latest test before the day. */
  lastDate: string | null
  lastOilRate: number | null
  lastWaterRate: number | null
  lastGasRate: number | null
  /** The day's test, when there is one. */
  test: WellTest | null
}

export interface TestSheet {
  batteryId: string
  batteryName: string
  routeName: string | null
  date: string
  isClosed: boolean
  closedThrough: string | null
  canChange: boolean
  version: string
  rows: TestSheetRow[]
}

export interface SaveTestRow extends Partial<Omit<SaveWellTest, 'date'>> {
  completionId: string
  remove?: boolean
}

export interface SaveTestSheet {
  date: string
  version: string
  /** Only the rows that changed. */
  rows: SaveTestRow[]
}

const testSheetKey = (batteryId: string, date: string) => [...testsKey, 'sheet', batteryId, date] as const

export function useTestBatteries() {
  return useQuery({
    queryKey: [...testsKey, 'batteries'],
    queryFn: async () => (await apiFetch<{ items: TestBattery[] }>('/api/app/well-tests/batteries')).items,
  })
}

export function useTestSheet(batteryId: string, date: string) {
  return useQuery({
    queryKey: testSheetKey(batteryId, date),
    queryFn: () => apiFetch<TestSheet>(`/api/app/well-tests/${batteryId}/sheet?Date=${date}`),
    // What is on screen is being typed over; it is read again when asked, not behind the user's back.
    refetchOnWindowFocus: false,
    staleTime: Infinity,
  })
}

/** Saves what changed. The answer is the sheet as it now is, which replaces the one on screen. */
export function useSaveTestSheet(batteryId: string, date: string) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (input: SaveTestSheet) => apiFetch<TestSheet>(`/api/app/well-tests/${batteryId}/save-sheet`, { method: 'POST', body: input }),
    onSuccess: async (sheet) => {
      queryClient.setQueryData(testSheetKey(batteryId, date), sheet)
      // Later days show this one as the last test, and so do the battery list and the wells' tabs.
      await queryClient.invalidateQueries({
        queryKey: testsKey,
        predicate: (query) => !(query.queryKey[1] === 'sheet' && query.queryKey[2] === batteryId && query.queryKey[3] === date),
      })
    },
  })
}
