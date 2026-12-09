import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { addMonths, isMonth, monthDays, monthLabel, monthOf, parseProductionSearch, thisMonth } from './month'

describe('month', () => {
  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['Date'] })
    vi.setSystemTime(new Date('2026-12-08T15:00:00Z'))
  })
  afterEach(() => vi.useRealTimers())

  it('knows this month and names months', () => {
    expect(thisMonth()).toBe('2026-12')
    expect(monthLabel('2026-12')).toBe('December 2026')
    expect(monthLabel('2026-02', 'short')).toBe('February')
    expect(monthOf('2026-11-30')).toBe('2026-11')
  })

  it('steps across a year end both ways', () => {
    expect(addMonths('2026-12', 1)).toBe('2027-01')
    expect(addMonths('2026-01', -1)).toBe('2025-12')
    expect(addMonths('2026-03', -14)).toBe('2025-01')
    expect(addMonths('2026-12', 0)).toBe('2026-12')
  })

  it('tells a month from anything else', () => {
    for (const good of ['2026-12', '1999-01']) {
      expect(isMonth(good)).toBe(true)
    }

    for (const bad of ['2026-13', '2026-00', '2026-1', '26-12', '2026-12-01', 'December', '', null, 202612]) {
      expect(isMonth(bad)).toBe(false)
    }
  })

  it('lists the days of a month, leap years included', () => {
    expect(monthDays('2026-12')).toHaveLength(31)
    expect(monthDays('2028-02').at(-1)).toBe('2028-02-29')
    expect(monthDays('2027-02')[0]).toBe('2027-02-01')
    expect(monthDays('2027-02')).toHaveLength(28)
  })

  it('reads the month and route from the address, dropping this month, later months and nonsense', () => {
    expect(parseProductionSearch({ month: '2026-11', route: 'route-n' })).toEqual({ month: '2026-11', route: 'route-n' })
    expect(parseProductionSearch({ month: '2026-12' })).toEqual({})
    expect(parseProductionSearch({ month: '2027-01' })).toEqual({})
    expect(parseProductionSearch({ month: 'soon', route: '', other: 1 })).toEqual({})
  })
})
