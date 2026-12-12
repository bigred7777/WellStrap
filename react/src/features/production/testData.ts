import { http, HttpResponse } from 'msw'
import { server } from '@/test/server'
import type { BatteryDay, BatteryMonth, BatteryMonthSummary, BatteryMonthWell, ProductionMonth, WellDay, WellMonth, WellHistory, WellHistoryPoint, WellProduction } from './api'

export const productionOnly = { grantedPolicies: { 'WellStrap.Production': true } }
export const productionAndMore = {
  grantedPolicies: { 'WellStrap.Production': true, 'WellStrap.Wells': true, 'WellStrap.Gauging': true, 'WellStrap.Gauging.Close': true },
}

export const batterySummary = (name: string, overrides: Partial<BatteryMonthSummary> = {}): BatteryMonthSummary => ({
  id: `bat-${name.toLowerCase().replace(/\s+/g, '-')}`,
  name,
  routeId: 'route-n',
  routeName: 'North route',
  wells: 6,
  oil: 401.15,
  water: 2210.6,
  gas: 640,
  daysGauged: 8,
  daysNotAllocated: 0,
  ...overrides,
})

/** The mockup's month: one battery with days not allocated, others whole, one not gauged, one with no route. */
export const productionMonth = (overrides: Partial<ProductionMonth> = {}): ProductionMonth => ({
  month: '2026-12',
  days: 8,
  batteries: [
    batterySummary('Mesa Verde Central', { wells: 7, oil: 333.42, water: 1033.6, gas: 728, daysNotAllocated: 2 }),
    batterySummary('Cottonwood North'),
    batterySummary('Red Bluff Battery', { routeId: 'route-s', routeName: 'South route', wells: 7, oil: 455.05, water: 1502.8, gas: 3120 }),
    batterySummary('Dry Fork Battery', { routeId: null, routeName: null, wells: 0, oil: 0, water: 0, gas: 0, daysGauged: 0 }),
  ],
  ...overrides,
})

/** Answers the month list for whatever month is asked, recording the months asked for. */
export function answerProductionMonth(data: ProductionMonth = productionMonth()) {
  const asked: string[] = []
  server.use(
    http.get('*/api/app/production/month', ({ request }) => {
      const month = new URL(request.url).searchParams.get('Month')!
      asked.push(month)
      return HttpResponse.json({ ...data, month })
    }),
  )
  return asked
}

export const batteryDay = (date: string, overrides: Partial<BatteryDay> = {}): BatteryDay => ({
  date,
  oil: 25.7,
  water: 36,
  gas: 142,
  oilStatus: 1,
  waterStatus: 1,
  gasStatus: 1,
  participants: 3,
  producing: 3,
  lackingTest: 0,
  oilTestTotal: 25.7,
  waterTestTotal: 18,
  gasTestTotal: 71,
  ...overrides,
})

export const monthWell = (n: number, overrides: Partial<BatteryMonthWell> = {}): BatteryMonthWell => ({
  completionId: `comp-${n}`,
  wellId: `well-${n}`,
  name: `Mesa Verde Unit # ${n}`,
  statusName: 'Active',
  isProducing: true,
  testDate: '2026-11-30',
  testOilRate: 4.2,
  testWaterRate: 12,
  testGasRate: 9,
  oilShare: 0.1634,
  days: [],
  ...overrides,
})

const volumes = (completionId: string, date: string, oil: number | null, water: number | null = 0, gas: number | null = 0) => ({
  date, completionId, oil, water, gas, hoursDown: 0,
})

/**
 * A battery's month in the spirit of the mockup: three wells for four gauged days. Well 3 left after
 * the 2nd; the 3rd was not allocated for want of a test; well 2's test is old.
 */
export const batteryMonth = (overrides: Partial<BatteryMonth> = {}): BatteryMonth => ({
  batteryId: 'bat-1',
  batteryName: 'Mesa Verde Central',
  routeName: 'North route',
  month: '2026-12',
  days: 8,
  closedThrough: '2026-11-30',
  canRecalculate: true,
  batteryDays: [
    batteryDay('2026-12-01'),
    batteryDay('2026-12-02', { oil: 24.1 }),
    batteryDay('2026-12-03', { oilStatus: 3, waterStatus: 3, gasStatus: 3, lackingTest: 1, participants: 3, oilTestTotal: null, waterTestTotal: null, gasTestTotal: null }),
    batteryDay('2026-12-04', { participants: 2, producing: 2, oilTestTotal: 7.3, oil: 7.3, gas: 0, gasTestTotal: null }),
  ],
  wells: [
    monthWell(1, {
      days: [
        volumes('comp-1', '2026-12-01', 4.2, 24, 18), volumes('comp-1', '2026-12-02', 3.94, 24, 18), volumes('comp-1', '2026-12-03', null, null, null),
        volumes('comp-1', '2026-12-04', 4.2, 36, 0),
      ],
    }),
    monthWell(2, {
      testDate: '2026-09-14', testOilRate: 3.1, testWaterRate: 0, testGasRate: 0, oilShare: 0.4247,
      days: [
        volumes('comp-2', '2026-12-01', 3.1), volumes('comp-2', '2026-12-02', 2.91), volumes('comp-2', '2026-12-03', null, null, null),
        volumes('comp-2', '2026-12-04', 3.1),
      ],
    }),
    monthWell(3, {
      testOilRate: 18.4, testWaterRate: 6, testGasRate: 62, oilShare: 0.716,
      days: [volumes('comp-3', '2026-12-01', 18.4, 12, 124), volumes('comp-3', '2026-12-02', 17.25, 12, 124)],
    }),
  ],
  ...overrides,
})

export const wellMonth = (month: string, overrides: Partial<WellMonth> = {}): WellMonth => ({
  month, completionId: 'comp-1', batteryNames: ['Mesa Verde Central'], oil: 158.1, water: 481.25, gas: 322, days: 30, daysAllocated: 30, daysProducing: 30,
  ...overrides,
})

export const wellDay = (date: string, overrides: Partial<WellDay> = {}): WellDay => ({
  date,
  completionId: 'comp-1',
  oil: 5.21,
  water: 16.1,
  gas: 11,
  hoursDown: 0,
  batteryId: 'bat-1',
  batteryName: 'Mesa Verde Central',
  oilShare: 0.119,
  oilStatus: 1,
  waterStatus: 1,
  gasStatus: 1,
  testDate: '2026-11-21',
  testOilRate: 5.1,
  testWaterRate: 15.3,
  testGasRate: 10,
  isProducing: true,
  ...overrides,
})

export const wellProduction = (overrides: Partial<WellProduction> = {}): WellProduction => ({
  completions: [{ completionId: 'comp-1', name: 'Mesa Verde Unit # 5' }],
  months: [
    wellMonth('2026-12', { oil: 31.84, water: 98.2, gas: 66, days: 8, daysAllocated: 6, daysProducing: 8 }),
    wellMonth('2026-11'),
    wellMonth('2026-10', { oil: 127.44, water: 390.02, gas: 258, days: 31, daysAllocated: 31, daysProducing: 24 }),
    wellMonth('2026-09', { batteryNames: ['Cottonwood North', 'Mesa Verde Central'], oil: 161.9, water: 502.77, gas: 331, days: 21, daysAllocated: 21, daysProducing: 21 }),
  ],
  ...overrides,
})

export const historyPoint = (date: string, overrides: Partial<WellHistoryPoint> = {}): WellHistoryPoint => ({
  date,
  completionId: 'comp-1',
  oil: 5.4,
  water: 16.6,
  gas: 11,
  netOil: 4.455,
  netWater: 16.6,
  netGas: 9.075,
  oilDays: 1,
  waterDays: 1,
  gasDays: 1,
  days: 1,
  ...overrides,
})

/** Four days, the second not allocated. */
export const wellHistory = (overrides: Partial<WellHistory> = {}): WellHistory => ({
  range: 0,
  monthly: false,
  from: '2026-09-10',
  to: '2026-12-08',
  completions: [{ completionId: 'comp-1', name: 'Mesa Verde Unit # 5' }],
  points: [
    historyPoint('2026-12-05', { oil: 5.44, water: 16.8 }),
    historyPoint('2026-12-06', { oil: null, water: null, gas: null, netOil: null, netWater: null, netGas: null, oilDays: 0, waterDays: 0, gasDays: 0 }),
    historyPoint('2026-12-07', { oil: 5.38, water: 16.62 }),
    historyPoint('2026-12-08', { oil: 5.21, water: 16.1 }),
  ],
  targets: [],
  ...overrides,
})
