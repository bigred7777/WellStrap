import { http, HttpResponse } from 'msw'
import { server } from '@/test/server'
import type { InjectionDay, WellInjection } from './injectionApi'
import type { EntryCompletion, WellTest, WellTests } from './testsApi'

export const wellAndGauging = {
  grantedPolicies: { 'WellStrap.Wells': true, 'WellStrap.Gauging': true, 'WellStrap.Gauging.Enter': true },
}

export const wellAndGaugingViewOnly = { grantedPolicies: { 'WellStrap.Wells': true, 'WellStrap.Gauging': true } }

export const entryCompletion = (n: number, overrides: Partial<EntryCompletion> = {}): EntryCompletion => ({
  completionId: `comp-${n}`,
  wellId: 'well-1',
  name: 'Mesa Verde Unit 2H',
  isOffered: true,
  ...overrides,
})

export const wellTest = (date: string, overrides: Partial<WellTest> = {}): WellTest => ({
  id: `test-${date}`,
  completionId: 'comp-1',
  completionName: 'Mesa Verde Unit 2H',
  date,
  testHours: null,
  oilVolume: null,
  waterVolume: null,
  gasVolume: null,
  gasInjected: null,
  oilRate: 18.4,
  waterRate: 6,
  gasRate: 62,
  useForAllocation: true,
  tubingPressure: 305,
  casingPressure: 870,
  linePressure: 60,
  choke: '24/64',
  strokesPerMinute: null,
  strokeLength: null,
  comments: null,
  canChange: true,
  ...overrides,
})

/** The Tests tab of the mockup: a test by volumes with gas injected, two by rates, one of them left out of allocation. */
export const wellTests = (overrides: Partial<WellTests> = {}): WellTests => ({
  canEnter: true,
  completions: [entryCompletion(1)],
  tests: [
    wellTest('2026-12-08', {
      testHours: 6, oilVolume: 4.5, waterVolume: 1.6, gasVolume: 40, gasInjected: 25, oilRate: 18, waterRate: 6.4, gasRate: 60,
      tubingPressure: 310, casingPressure: 880, linePressure: 62,
    }),
    wellTest('2026-11-12'),
    wellTest('2026-10-14', {
      oilRate: 9.1, waterRate: 2.2, gasRate: 31, useForAllocation: false, comments: 'Lift gas was down half the day',
      tubingPressure: 180, casingPressure: 640, linePressure: 58,
    }),
  ],
  ...overrides,
})

export function answerWellTests(data: WellTests = wellTests()) {
  server.use(http.get('*/api/app/well-tests/well-1/for-well', () => HttpResponse.json(data)))
}

export const injectionDay = (date: string, overrides: Partial<InjectionDay> = {}): InjectionDay => ({
  completionId: 'comp-1',
  completionName: 'Mesa Verde Unit 19',
  product: 1,
  date,
  reading: 96410,
  adjustment: 0,
  tubingPressure: 1235,
  casingPressure: 15,
  comments: null,
  volume: 288,
  isEstimated: false,
  canChange: true,
  ...overrides,
})

/** The Injection tab of the mockup: water read most days with one day missed, and a CO2 meter beside it. */
export const wellInjection = (overrides: Partial<WellInjection> = {}): WellInjection => ({
  canEnter: true,
  completions: [entryCompletion(1, { name: 'Mesa Verde Unit 19' })],
  days: [
    injectionDay('2026-12-07', { reading: 96410, volume: 289, isEstimated: true }),
    injectionDay('2026-12-07', { product: 3, reading: 20118, volume: 410, tubingPressure: 1410 }),
    injectionDay('2026-12-06', { reading: null, adjustment: null, tubingPressure: null, casingPressure: null, volume: 289, isEstimated: true }),
    injectionDay('2026-12-05', { reading: 95832, volume: -301.5, tubingPressure: 1230, casingPressure: 10, comments: 'Meter replaced.' }),
  ],
  ...overrides,
})

export function answerWellInjection(data: WellInjection = wellInjection()) {
  server.use(http.get('*/api/app/injection/well-1/for-well', () => HttpResponse.json(data)))
}

export interface SentEntry {
  method: string
  path: string
  body: unknown
}

/** Records every change sent to an entry service, answering each with `answer` (or as `respond` says). */
export function recordEntryChanges(service: 'well-tests' | 'injection', answer: object = {}, respond?: () => Response | undefined): SentEntry[] {
  const sent: SentEntry[] = []
  const record = async ({ request }: { request: Request }) => {
    const url = new URL(request.url)
    const text = await request.text()
    sent.push({ method: request.method, path: url.pathname.replace(`/api/app/${service}/`, '') + url.search, body: text ? JSON.parse(text) : undefined })
    return respond?.() ?? HttpResponse.json(answer)
  }
  server.use(http.post(`*/api/app/${service}/*`, record), http.delete(`*/api/app/${service}/*`, record))
  return sent
}

/** A refusal as the server words it. */
export const refusal = (code: string, message: string) =>
  HttpResponse.json({ error: { code, message } }, { status: 403 })
