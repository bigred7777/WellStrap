import { http, HttpResponse } from 'msw'
import { server } from '@/test/server'
import type { Inspection, PumpingUnit, WellPumpingUnits } from './api'

const noWeight = { main: null, auxiliary: null, fromEnd: null }

/** Twelve grades, all one grade but the parts named: `grades(1, { 6: 3 })` is all Good with a Poor tail bearing. */
export const grades = (all: number, set: Record<number, number> = {}) => Array.from({ length: 12 }, (_, i) => set[i] ?? all)

export const inspection = (id: string, date: string, overrides: Partial<Inspection> = {}): Inspection => ({
  id, date, inspectedBy: 'D. Ortiz', company: 'Llano Unit Service', strokesPerMinute: 8.3, strokeLength: 86, running: 3, runTimePercent: 62,
  grades: grades(1), gearOilNeedsChanging: false, comments: null, worst: 1, found: '', ...overrides,
})

/** The mockup's unit on Mesa Verde Unit # 14. */
export const unit = (overrides: Partial<PumpingUnit> = {}): PumpingUnit => ({
  id: 'unit-1', wellId: 'well-1', completionId: 'comp-1', setOn: '2019-03-04', takenOff: null, maker: 'Halvorsen', type: 'Conventional',
  designation: 'C-228D-213-86', peakTorque: 228, structureRating: 213, maxStroke: 86, strokes: [54, 64, 74, 86], strokeInUse: 86, gearRatio: 28.9, rotation: 1,
  counterbalance: 1, serialNumber: 'HV-40711', gearboxSerial: 'G-22190', yearBuilt: 2011,
  counterweights: [{ main: '3CRO', auxiliary: '2 × 3BS', fromEnd: 6 }, { main: '3CRO', auxiliary: '2 × 3BS', fromEnd: 6 }, { main: '3CRO', auxiliary: null, fromEnd: 9.5 }, { ...noWeight }],
  motorKind: 1, motorMaker: 'Ridgeline', horsepower: 30, motorRpm: 1170, motorFrame: '326T', motorSerial: 'RL-88213', motorSheave: 7.5, unitSheave: 36, beltCount: 4,
  beltSize: 'C-158', comments: null, expectedSpm: 8.4, due: '2027-01-18', daysOverdue: null,
  inspections: [
    inspection('insp-3', '2026-01-18', { grades: grades(1, { 8: 2, 10: 2 }), worst: 2, found: 'Gearbox seals (Fair) · Belts and sheaves (Fair)', comments: 'Slight weep at the slow-speed seal.' }),
    inspection('insp-2', '2025-01-09', { strokesPerMinute: 8.4, runTimePercent: 58, comments: 'Gear oil changed.' }),
    inspection('insp-1', '2024-02-02', {
      inspectedBy: 'M. Reyes', company: null, strokesPerMinute: 7.1, strokeLength: 74, running: 1, runTimePercent: null, grades: grades(1, { 6: 3, 0: 2 }), worst: 3,
      found: 'Tail bearing (Poor) · Brake (Fair)', comments: 'Tail bearing noisy.',
    }),
  ],
  ...overrides,
})

export const earlier = unit({
  id: 'unit-0', setOn: '2008-06-12', takenOff: '2019-03-03', designation: 'C-160D-173-64', horsepower: 20, due: null, expectedSpm: 9.1,
  inspections: [inspection('insp-0', '2015-05-05')],
})

export const view = (overrides: Partial<WellPumpingUnits['completions'][number]> = {}, more: WellPumpingUnits['completions'] = []): WellPumpingUnits => ({
  intervalMonths: 12,
  completions: [
    { completionId: 'comp-1', completionName: 'San Andres', current: unit(), earlier: [earlier], lastTest: { date: '2026-11-02', strokesPerMinute: 8.5, strokeLength: 86 }, ...overrides },
    ...more,
  ],
})

export const suggestions = { makers: ['Halvorsen', 'Tamarack'], types: ['Air balanced', 'Conventional'], motorMakers: ['Corvid', 'Ridgeline'], companies: ['Llano Unit Service'], inspectors: ['D. Ortiz', 'M. Reyes'] }

export function answerUnits(data: WellPumpingUnits = view()) {
  server.use(
    http.get('*/api/app/pumping-units/well-1/for-well', () => HttpResponse.json(data)),
    http.get('*/api/app/pumping-units/suggestions', () => HttpResponse.json(suggestions)),
  )
}

/** Keeps what a save sends, and answers with the view given. */
export function record(method: 'post' | 'put' | 'delete', path: string, answer: WellPumpingUnits = view()) {
  const sent: unknown[] = []
  server.use(
    http[method](`*/api/app/pumping-units/${path}`, async ({ request }) => {
      sent.push(method === 'delete' ? null : await request.json())
      return HttpResponse.json(answer)
    }),
  )
  return sent
}
