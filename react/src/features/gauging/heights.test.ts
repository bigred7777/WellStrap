import { describe, expect, it } from 'vitest'
import { formatHeight, heightText, isValidHeight, parseHeight } from './heights'

describe('heights', () => {
  it('reads feet and inches in the ways people type them', () => {
    expect(parseHeight('12 6.5')).toBe(150.5)
    expect(parseHeight(`12'6 1/2"`)).toBe(150.5)
    expect(parseHeight(`12' 6.5"`)).toBe(150.5)
    expect(parseHeight('12-6.25')).toBe(150.25)
    expect(parseHeight('12 - 6')).toBe(150)
    expect(parseHeight('12 6 3/4')).toBe(150.75)
    expect(parseHeight('12ft 6in')).toBe(150)
    expect(parseHeight('  8 0.25 ')).toBe(96.25)
    expect(parseHeight('0 11.75')).toBe(11.75)
    expect(parseHeight('50 0')).toBe(600)
  })

  it('takes a bare number under 50 as feet and 50 or more as inches', () => {
    expect(parseHeight('12')).toBe(144)
    expect(parseHeight(`12'`)).toBe(144)
    expect(parseHeight('12.5')).toBe(150)
    expect(parseHeight('0')).toBe(0)
    expect(parseHeight('49')).toBe(588)
    expect(parseHeight('50')).toBe(50)
    expect(parseHeight('150')).toBe(150)
    expect(parseHeight('84.5')).toBe(84.5)
    expect(parseHeight('30"')).toBe(30)
    expect(parseHeight('6 1/2"')).toBe(6.5)
    expect(parseHeight('600')).toBe(600)
  })

  it('returns null for what it cannot read or what is off the quarter inch', () => {
    for (const text of ['', '   ', 'abc', '12 13', '12 12', '12 6.1', '120.1', '12 6 1/3', '1/2', '12 1/2 6', '12 6 7', '1 2 3 4', '-5', '601', '51 0', '12.5 6', '12 6.5 1/4', '12 6 1/0']) {
      expect(parseHeight(text), text).toBeNull()
    }
  })

  it('formats inches as feet, inches and quarters', () => {
    expect(formatHeight(150.5)).toBe(`12' 6 1/2"`)
    expect(formatHeight(144)).toBe(`12' 0"`)
    expect(formatHeight(0.25)).toBe(`0' 0 1/4"`)
    expect(formatHeight(96.25)).toBe(`8' 0 1/4"`)
    expect(formatHeight(11.75)).toBe(`0' 11 3/4"`)
    expect(formatHeight(0)).toBe(`0' 0"`)
  })

  it('writes a height for a cell so that reading it back gives the same height', () => {
    expect(heightText(150.5)).toBe('12 6.5')
    expect(heightText(144)).toBe('12 0')
    expect(heightText(null)).toBe('')
    for (let quarters = 0; quarters <= 2400; quarters += 7) {
      expect(parseHeight(heightText(quarters / 4))).toBe(quarters / 4)
    }
  })

  it('knows a valid height', () => {
    expect(isValidHeight(150.25)).toBe(true)
    expect(isValidHeight(150.1)).toBe(false)
    expect(isValidHeight(-1)).toBe(false)
    expect(isValidHeight(600.25)).toBe(false)
  })
})
