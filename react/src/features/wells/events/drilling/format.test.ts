import { describe, expect, it } from 'vitest'
import { clock, feet, fromField, lineInWords, logHours, toField } from './format'

describe('drilling formats', () => {
  it('writes a clock time the way a tour sheet does', () => {
    expect(['06:00:00', '14:30:00', '00:15:00', '12:00:00', '23:45:00'].map(clock)).toEqual(['6:00 AM', '2:30 PM', '12:15 AM', '12:00 PM', '11:45 PM'])
    expect(clock(null)).toBe('')
    expect(toField('14:30:00')).toBe('14:30')
    expect(fromField('14:30')).toBe('14:30:00')
  })

  it('writes depths and hours', () => {
    expect([5120, 1849.5, null].map(feet)).toEqual(['5,120', '1,849.5', ''])
    expect(logHours(8.5)).toBe('8.50')
  })

  it('says what a typed end time adds, and when it falls on the next day', () => {
    expect(lineInWords('06:00:00', null, '14:30')).toEqual({ nextDay: false, hours: 8.5 })
    expect(lineInWords('06:00:00', '23:30:00', '05:30')).toEqual({ nextDay: true, hours: 6 })
    // The start itself is the end of the day.
    expect(lineInWords('06:00:00', '05:30:00', '06:00')).toEqual({ nextDay: true, hours: 0.5 })
    // Not after the line before it.
    expect(lineInWords('06:00:00', '23:30:00', '15:00')).toBeNull()
    expect(lineInWords('06:00:00', null, '')).toBeNull()
  })
})
