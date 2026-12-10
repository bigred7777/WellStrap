import { describe, expect, it } from 'vitest'
import { parseReportSearch } from './search'

describe('parseReportSearch', () => {
  it('keeps dates, ids, the choice and whether it was run', () => {
    expect(
      parseReportSearch({ from: '2026-12-01', to: '2026-12-03', routeId: 'route-1', batteryId: 'bat-1', wellId: 'well-1', recordId: 'str-1', option: 'latest', run: 1 }),
    ).toEqual({ from: '2026-12-01', to: '2026-12-03', routeId: 'route-1', batteryId: 'bat-1', wellId: 'well-1', recordId: 'str-1', option: 'latest', run: 1 })
  })

  it('drops what is not a date or is empty, and anything it does not know', () => {
    expect(parseReportSearch({ from: 'yesterday', to: '2026-13-40', routeId: '', leaseId: 7, run: 'yes', extra: 'x', option: '' })).toEqual({})
    expect(parseReportSearch({ run: '1' })).toEqual({ run: 1 })
  })
})
