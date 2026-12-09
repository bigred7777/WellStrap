import { describe, expect, it } from 'vitest'
import { describeSource, testRates } from './testRates'

describe('testRates', () => {
  it('turns what was measured over the hours into a day, to the hundredth', () => {
    expect(testRates(6, 4.5, 1.6, 40, null)).toEqual({ oil: 18, water: 6.4, gas: 160 })
    expect(testRates(24, 6, 14, 0, null)).toEqual({ oil: 6, water: 14, gas: 0 })
    expect(testRates(7, 1, 1, 1, null)).toEqual({ oil: 3.43, water: 3.43, gas: 3.43 })
  })

  it('takes gas injected off the gas measured and never goes below zero', () => {
    expect(testRates(6, 4.5, 1.6, 40, 25)?.gas).toBe(60)
    expect(testRates(24, 1, 1, 30, 45)?.gas).toBe(0)
  })

  it('gives zero for what was not measured', () => {
    expect(testRates(12, 3, null, null, null)).toEqual({ oil: 6, water: 0, gas: 0 })
  })

  it('has no rates without usable hours', () => {
    expect(testRates(null, 4, 1, 2, null)).toBeNull()
    expect(testRates(0, 4, 1, 2, null)).toBeNull()
    expect(testRates(745, 4, 1, 2, null)).toBeNull()
    expect(testRates(Number.NaN, 4, 1, 2, null)).toBeNull()
  })
})

describe('describeSource', () => {
  it('says where a test’s rates came from', () => {
    expect(describeSource({ testHours: null, oilVolume: null, waterVolume: null, gasVolume: null, gasInjected: null })).toBe('Rates as typed')
    expect(describeSource({ testHours: 6, oilVolume: 4.5, waterVolume: 1.6, gasVolume: 40, gasInjected: 25 })).toBe(
      '4.50 / 1.60 / 40 over 6 h, 25 MCF injected',
    )
    expect(describeSource({ testHours: 24, oilVolume: 6, waterVolume: null, gasVolume: null, gasInjected: null })).toBe('6.00 / — / — over 24 h')
  })
})
