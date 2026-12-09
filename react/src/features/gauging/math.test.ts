import { describe, expect, it } from 'vitest'
import { addDays, daysBetween, productTotal, round2, shareCents, tankBarrels, yesterdayCents } from './math'

// The same cases as the server's TankTableTests and GaugingMathTests.
const rows = [
  { height: 60, barrels: 100, barrelsPerInch: 1.6 },
  { height: 120, barrels: 200, barrelsPerInch: 1.7 },
]

describe('gauging math', () => {
  it('without a table gives height times the factor, to the cent', () => {
    expect(tankBarrels(150.25, 1.67)).toBe(250.92)
    expect(tankBarrels(122, 1.67)).toBe(203.74)
    expect(tankBarrels(96.25, 1.67)).toBe(160.74)
    expect(tankBarrels(0, 1.67)).toBe(0)
  })

  it('rounds halves away from zero where floating point would not', () => {
    // 84.5 x 1.67 is 141.115 exactly; in floating point it is a hair under.
    expect(tankBarrels(84.5, 1.67)).toBe(141.12)
    expect(round2(141.115)).toBe(141.12)
    expect(round2(-1.005)).toBe(-1.01)
    expect(round2(2.344)).toBe(2.34)
  })

  it('uses the row at a gauge, and backs off from the row above between rows', () => {
    expect(tankBarrels(60, 9.99, rows)).toBe(100)
    expect(tankBarrels(120, 9.99, rows)).toBe(200)
    expect(tankBarrels(90, 9.99, rows)).toBe(149)
    expect(tankBarrels(59.75, 9.99, rows)).toBe(99.6)
  })

  it('backs off from the first row below it and adds to the top row above it', () => {
    expect(tankBarrels(30, 9.99, rows)).toBe(52)
    expect(tankBarrels(130, 9.99, rows)).toBe(217)
    expect(tankBarrels(45, 9.99, [{ height: 132, barrels: 210, barrelsPerInch: 1.5 }])).toBe(79.5)
  })

  it('takes no notice of the order the rows come in, and an empty table is no table', () => {
    expect(tankBarrels(90, 9.99, [...rows].reverse())).toBe(149)
    expect(tankBarrels(100, 2, [])).toBe(200)
    expect(tankBarrels(100, 2, null)).toBe(200)
  })

  it('places yesterday on the line between the last gauge and today', () => {
    expect(yesterdayCents(20040, 22044, 1)).toBe(20040)
    expect(yesterdayCents(20040, 22044, 2)).toBe(21042)
    // 167.00 to 233.80 over four days: the third day is 217.10.
    expect(yesterdayCents(16700, 23380, 4)).toBe(21710)
    expect(yesterdayCents(100, 0, 3)).toBe(33)
  })

  it('shares a meter volume equally, the last day taking the remainder', () => {
    expect(shareCents(30100, 1)).toBe(30100)
    expect(shareCents(30100, 3)).toBe(10034)
    expect(shareCents(30000, 3)).toBe(10000)
    expect(shareCents(-100, 3)).toBe(-34)
  })

  it('adds the parts of a product', () => {
    expect(productTotal({ stock: 360.72, previousStock: 364.48, meters: 0, tickets: 85.59, direct: 0 })).toBe(81.83)
    expect(productTotal({ stock: 0, previousStock: 0, meters: 169, tickets: 0, direct: 21 })).toBe(190)
    expect(productTotal({ stock: 183.7, previousStock: 200.4, meters: 0, tickets: 0, direct: 0 })).toBe(-16.7)
  })

  it('counts and moves days', () => {
    expect(daysBetween('2026-12-05', '2026-12-08')).toBe(3)
    expect(daysBetween('2026-02-28', '2026-03-01')).toBe(1)
    expect(addDays('2026-12-31', 1)).toBe('2027-01-01')
    expect(addDays('2026-03-01', -1)).toBe('2026-02-28')
  })
})
