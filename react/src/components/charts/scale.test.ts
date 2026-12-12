import { describe, expect, it } from 'vitest'
import { linearScale, logScale, timeScale } from './scale'

describe('linearScale', () => {
  it('has round ticks from zero', () => {
    const scale = linearScale([3, 47, 82])
    expect(scale.ticks).toEqual([0, 20, 40, 60, 80, 100])
    expect(scale.at(0)).toBe(0)
    expect(scale.at(100)).toBe(1)
    expect(scale.at(50)).toBe(0.5)
  })

  it('need not include zero', () => {
    const scale = linearScale([2800, 4400], { includeZero: false })
    expect(scale.ticks[0]).toBeLessThanOrEqual(2800)
    expect(scale.ticks[0]).toBeGreaterThan(0)
    expect(scale.ticks[scale.ticks.length - 1]).toBeGreaterThanOrEqual(4400)
    expect(scale.ticks.length).toBeGreaterThanOrEqual(3)
    expect(scale.ticks.length).toBeLessThanOrEqual(7)
  })

  it('still has a range when every value is the same', () => {
    const scale = linearScale([5, 5, 5])
    expect(scale.ticks.length).toBeGreaterThanOrEqual(2)
    expect(scale.at(5)).toBeGreaterThan(0)
    expect(scale.at(5)).toBeLessThanOrEqual(1)

    const apart = linearScale([5, 5, 5], { includeZero: false })
    expect(apart.ticks.length).toBeGreaterThanOrEqual(2)
    expect(Number.isFinite(apart.at(5))).toBe(true)
  })

  it('runs from 0 to 1 when there is nothing but zeros, or nothing', () => {
    expect(linearScale([0, 0]).ticks).toEqual([0, 1])
    expect(linearScale([]).ticks).toEqual([0, 1])
  })

  it('reaches below zero for a negative value', () => {
    const scale = linearScale([-12, 30])
    expect(scale.ticks[0]).toBeLessThanOrEqual(-12)
    expect(scale.ticks).toContain(0)
  })
})

describe('logScale', () => {
  it('has a tick at each decade and minor ones at 2 and 5', () => {
    const scale = logScale([12, 96])
    expect(scale.ticks).toEqual([10, 100])
    expect(scale.minor).toEqual([20, 50])
    expect(scale.at(10)).toBe(0)
    expect(scale.at(100)).toBe(1)
    expect(scale.at(0)).toBe(0)
  })

  it('goes below one', () => {
    expect(logScale([0.4, 3]).ticks).toEqual([0.1, 1, 10])
  })

  it('has a decade to show when there is nothing above zero', () => {
    expect(logScale([0, 0]).ticks).toEqual([1, 10])
    expect(logScale([]).ticks).toEqual([1, 10])
  })

  it('gives a value on a decade a decade above it', () => {
    expect(logScale([10, 10]).ticks).toEqual([10, 100])
  })
})

describe('timeScale', () => {
  it('marks the 1st and 15th over a few months', () => {
    const scale = timeScale('2026-09-13', '2026-12-11')
    expect(scale.ticks.map((x) => x.date)).toEqual(['2026-09-15', '2026-10-01', '2026-10-15', '2026-11-01', '2026-11-15', '2026-12-01'])
    expect(scale.ticks[0].label).toBe('Sep 15')
    expect(scale.at('2026-09-13')).toBe(0)
    expect(scale.at('2026-12-11')).toBe(1)
  })

  it('marks every fifth day over a month', () => {
    const scale = timeScale('2026-12-01', '2026-12-31')
    expect(scale.ticks.map((x) => x.label)).toEqual(['Dec 1', 'Dec 5', 'Dec 10', 'Dec 15', 'Dec 20', 'Dec 25', 'Dec 31'])
    expect(timeScale('2028-02-01', '2028-02-29').ticks.map((x) => x.label)).toEqual(['Feb 1', 'Feb 5', 'Feb 10', 'Feb 15', 'Feb 20', 'Feb 25', 'Feb 29'])
    // A stretch that is not a whole month has no end tick of its own.
    expect(timeScale('2026-11-20', '2026-12-12').ticks.map((x) => x.label)).toEqual(['Nov 20', 'Nov 25', 'Dec 1', 'Dec 5', 'Dec 10'])
  })

  it('marks each month over a year', () => {
    const scale = timeScale('2025-12-12', '2026-12-11')
    expect(scale.ticks.map((x) => x.date)).toEqual([
      '2026-01-01', '2026-02-01', '2026-03-01', '2026-04-01', '2026-05-01', '2026-06-01',
      '2026-07-01', '2026-08-01', '2026-09-01', '2026-10-01', '2026-11-01', '2026-12-01'
    ])
    expect(scale.ticks[0].label).toBe('Jan 2026')
    expect(scale.ticks[1].label).toBe('Feb')
  })

  it('marks January and July over three years', () => {
    const scale = timeScale('2024-01-01', '2026-12-01')
    expect(scale.ticks.map((x) => x.date)).toEqual(['2024-01-01', '2024-07-01', '2025-01-01', '2025-07-01', '2026-01-01', '2026-07-01'])
    expect(scale.ticks.map((x) => x.label)).toEqual(['Jan 2024', 'Jul', 'Jan 2025', 'Jul', 'Jan 2026', 'Jul'])
  })

  it('marks each January over many years', () => {
    const scale = timeScale('2010-03-01', '2026-12-01')
    expect(scale.ticks[0]).toEqual({ date: '2011-01-01', label: '2011' })
    expect(scale.ticks.every((x) => x.date.endsWith('-01-01'))).toBe(true)
    expect(scale.ticks.length).toBeLessThanOrEqual(10)
  })

  it('puts a single day in the middle', () => {
    const scale = timeScale('2026-12-01', '2026-12-01')
    expect(scale.at('2026-12-01')).toBe(0.5)
    expect(scale.ticks).toEqual([{ date: '2026-12-01', label: 'Dec 1' }])
  })
})
