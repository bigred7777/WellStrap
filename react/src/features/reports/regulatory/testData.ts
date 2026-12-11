import { dispositionCodes } from '@/features/setup/dispositionCodes.testData'
import type { RegulatoryLine, RegulatoryMonth } from './api'

const line = (overrides: Partial<RegulatoryLine>): RegulatoryLine => ({
  kind: 1, district: '08', regulatoryId: null, label: '', className: 'Oil', batteryId: 'bat-1', batteryName: 'Mesa Verde Central', comminglePermit: null,
  oilOpening: 0, oilProduction: 0, oilDispositions: 0, oilNoCode: 0, oilClosing: 0, gasProduction: 0, gasDispositions: 0, gasNoCode: 0, dispositions: [],
  ...overrides,
})

/** March 2026 as the mockup has it: two IDs on one battery, and on another an ID, a well with none and a day nobody was allocated. */
export const march: RegulatoryMonth = {
  year: 2026,
  month: 3,
  isPartial: false,
  lines: [
    line({ regulatoryId: '08412', label: 'Mesa Verde Unit', comminglePermit: '00417', oilOpening: 412, oilProduction: 3180, oilDispositions: 2958, oilClosing: 634, gasProduction: 4870, gasDispositions: 4870 }),
    line({ regulatoryId: '09177', label: 'Cottonwood Draw', batteryId: 'bat-2', batteryName: 'Cottonwood Draw', oilOpening: 220, oilProduction: 1460, oilDispositions: 1250, oilNoCode: 120, oilClosing: 310, gasProduction: 2110, gasDispositions: 2110 }),
    line({ regulatoryId: '214377', label: 'Mesa Verde Gas Unit # 1', className: 'Gas', comminglePermit: '00417', oilOpening: 38, oilProduction: 212, oilDispositions: 190, oilClosing: 60, gasProduction: 18640, gasDispositions: 18640 }),
    line({ kind: 2, label: 'Cottonwood Draw # 7', batteryId: 'bat-2', batteryName: 'Cottonwood Draw', oilOpening: 12, oilProduction: 96, oilDispositions: 84, oilClosing: 24, gasProduction: 130, gasDispositions: 130 }),
    line({ kind: 3, district: null, label: 'Not allocated', className: null, batteryId: 'bat-2', batteryName: 'Cottonwood Draw', gasProduction: 40, gasNoCode: 40 }),
  ],
  totals: { oilOpening: 682, oilProduction: 4948, oilDispositions: 4482, oilNoCode: 120, oilClosing: 1028, gasProduction: 25790, gasDispositions: 25750, gasNoCode: 40 },
  checks: {
    daysNotClosed: [{ batteryId: 'bat-2', batteryName: 'Cottonwood Draw', dates: ['2026-03-30', '2026-03-31'] }],
    noCode: [
      { batteryId: 'bat-2', batteryName: 'Cottonwood Draw', product: 1, source: 2, reason: 3, label: 'Run tickets with no disposition', volume: 120 },
      { batteryId: 'bat-2', batteryName: 'Cottonwood Draw', product: 2, source: 1, reason: 2, label: 'Check', volume: 40 },
    ],
    noId: [{ wellId: 'well-7', wellName: 'Cottonwood Draw # 7' }],
    daysNotAllocated: [{ batteryId: 'bat-2', batteryName: 'Cottonwood Draw', dates: ['2026-03-09'] }],
  },
  codes: dispositionCodes,
}

/** A month with nothing wrong and nothing in it. */
export const empty: RegulatoryMonth = {
  year: 2026, month: 2, isPartial: false, lines: [],
  totals: { oilOpening: 0, oilProduction: 0, oilDispositions: 0, oilNoCode: 0, oilClosing: 0, gasProduction: 0, gasDispositions: 0, gasNoCode: 0 },
  checks: { daysNotClosed: [], noCode: [], noId: [], daysNotAllocated: [] },
  codes: dispositionCodes,
}
