import { describe, expect, it } from 'vitest'
import { downFor, formatHours, formatTime, joinTime, splitTime } from './format'

describe('event times', () => {
  it('reads a time as it was typed, whatever zone the browser is in', () => {
    expect(formatTime('2026-12-08T14:30:00')).toBe('Dec 8, 2026, 2:30 PM')
    expect(formatTime('2026-06-03T09:15:00')).toBe('Jun 3, 2026, 9:15 AM')
    expect(formatTime('2026-06-03T00:05:00')).toBe('Jun 3, 2026, 12:05 AM')
    expect(formatTime('2026-06-03T12:00:00')).toBe('Jun 3, 2026, 12:00 PM')
    expect(formatTime(null)).toBe('')
  })

  it('splits a time into the two inputs and joins them again with no zone', () => {
    expect(splitTime('2026-12-08T14:30:00')).toEqual({ date: '2026-12-08', time: '14:30' })
    expect(joinTime('2026-12-08', '14:30')).toBe('2026-12-08T14:30:00')
    expect(joinTime('2026-12-08', '')).toBeNull()
    expect(joinTime('', '14:30')).toBeNull()
  })

  it('shows hours to one decimal and long downtime as days and hours', () => {
    expect(formatHours(5.5)).toBe('5.5')
    expect(formatHours(89.25)).toBe('89.3')
    expect(formatHours(0)).toBe('0.0')
    expect(formatHours(null)).toBe('')
    expect(downFor(2.2)).toBe('2 h')
    expect(downFor(0.4)).toBe('under 1 h')
    expect(downFor(33.5)).toBe('1 d 9 h')
    expect(downFor(664)).toBe('27 d 16 h')
    expect(downFor(48)).toBe('2 d')
  })
})
