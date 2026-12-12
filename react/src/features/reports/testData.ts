import { http, HttpResponse } from 'msw'
import { server } from '@/test/server'
import type { ReportChoices, ReportInfo, ReportResult } from './api'
import { columnTypes, reportDates, reportGroups } from './api'

export const canReport = {
  grantedPolicies: { 'WellStrap.Reports': true, 'WellStrap.Wells': true, 'WellStrap.Gauging': true, 'WellStrap.Production': true },
}

export const info = (key: string, overrides: Partial<ReportInfo> = {}): ReportInfo => ({
  key,
  group: reportGroups.batteryProduction,
  title: 'Daily production',
  description: "Each battery's oil, water and gas per day, with comments.",
  dates: reportDates.range,
  filters: ['operator', 'battery', 'route', 'foreman', 'superintendent'],
  needsWell: false,
  needsRecord: null,
  optionLabel: null,
  options: [],
  groupLabel: 'Battery',
  columns: [
    { key: 'date', label: 'Date', type: columnTypes.date, decimals: 0, total: false },
    { key: 'oil', label: 'Oil (bbl)', type: columnTypes.number, decimals: 2, total: true },
    { key: 'gas', label: 'Gas (MCF)', type: columnTypes.integer, decimals: 0, total: true },
    { key: 'comments', label: 'Comments', type: columnTypes.text, decimals: 0, total: false },
  ],
  ...overrides,
})

export const reportList = (): ReportInfo[] => [
  info('daily-production'),
  info('stock-on-hand', { title: 'Stock on hand', description: 'Barrels in each tank on a day.', dates: reportDates.day }),
  info('well-test-detail', {
    group: reportGroups.wellProduction,
    title: 'Well test detail',
    description: "Tests in a range, or each well's most recent.",
    filters: ['operator', 'lease', 'battery', 'route', 'foreman', 'superintendent'],
    optionLabel: 'Show',
    options: [
      { value: 'range', label: 'Tests in the range', dates: reportDates.range },
      { value: 'latest', label: "Each well's most recent test", dates: reportDates.none },
    ],
  }),
  info('injection-monthly', { group: reportGroups.injection, title: 'Injection monthly', description: 'Volume and pressure range per well per month.', dates: reportDates.monthRange }),
  info('well-list', { group: reportGroups.wells, title: 'Well list', description: 'Wells with lease, operator, status, lift and identifiers.', dates: reportDates.none, groupLabel: 'Lease' }),
  info('casing', { group: reportGroups.downhole, title: 'Casing', description: 'Casing and liners in the hole, with components.', dates: reportDates.asOf, filters: ['lease'] }),
]

export const choices = (): ReportChoices => ({
  operators: [{ id: 'op-1', name: 'Juniper Basin Oil' }],
  leases: [{ id: 'lease-1', name: 'Arroyo State' }],
  batteries: [
    { id: 'bat-1', name: 'Mesa Verde Central' },
    { id: 'bat-2', name: 'Cottonwood North' },
  ],
  routes: [{ id: 'route-1', name: 'North Loop' }],
  foremen: [{ id: 'fm-1', name: 'Dana Ortiz' }],
  superintendents: [],
})

export const result = (overrides: Partial<ReportResult> = {}): ReportResult => ({
  info: info('daily-production'),
  ranAt: '2026-12-09T23:44:00Z',
  ranAtText: 'Dec 9, 2026 5:44 PM CST',
  dates: reportDates.range,
  from: '2026-12-01',
  to: '2026-12-03',
  filtersText: 'Dec 1 to Dec 3, 2026 · Route: North Loop',
  groups: [
    {
      heading: 'Mesa Verde Central',
      rows: [
        { cells: ['2026-12-01', 25.72, 118, null], note: null },
        { cells: ['2026-12-02', 24.9, 1121, 'Tank 2 not gauged'], note: 'est.' },
      ],
      subtotals: [null, 50.62, 1239, null],
      rowCount: 2,
    },
    { heading: 'Cottonwood North', rows: [{ cells: ['2026-12-01', 41, 64, null], note: null }], subtotals: [null, 41, 64, null], rowCount: 1 },
  ],
  totals: [null, 91.62, 1303, null],
  rowCount: 3,
  shownCount: 3,
  cutOff: false,
  ...overrides,
})

/** Answers the list and the choices, and records every run and download asked for. */
export function answerReports(run: (input: Record<string, unknown>) => Response | ReportResult = () => result()) {
  const runs: Record<string, unknown>[] = []
  const downloads: Record<string, unknown>[] = []
  server.use(
    http.get('*/api/app/reports', () => HttpResponse.json(reportList())),
    http.get('*/api/app/reports/choices', () => HttpResponse.json(choices())),
    http.post('*/api/app/reports/run', async ({ request }) => {
      const input = (await request.json()) as Record<string, unknown>
      runs.push(input)
      const answer = run(input)
      return answer instanceof Response ? answer : HttpResponse.json(answer)
    }),
    http.post('*/api/app/reports/download', async ({ request }) => {
      downloads.push((await request.json()) as Record<string, unknown>)
      return new HttpResponse(new Uint8Array([80, 75, 3, 4]), {
        headers: {
          'Content-Type': 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet',
          'Content-Disposition': `attachment; filename="Daily production 2026-12-01 to 2026-12-03.xlsx"; filename*=UTF-8''Daily%20production%202026-12-01%20to%202026-12-03.xlsx`,
        },
      })
    }),
  )
  return { runs, downloads }
}
