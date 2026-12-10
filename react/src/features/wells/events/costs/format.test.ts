import { describe, expect, it } from 'vitest'
import { amount, money, parseAmount } from './format'

describe('money', () => {
  it('writes dollars and cents, and a credit in parentheses', () => {
    expect(money(13620)).toBe('$13,620.00')
    expect(money(0.01)).toBe('$0.01')
    expect(money(-1200)).toBe('($1,200.00)')
    expect(money(0)).toBe('$0.00')
    expect(amount(3325)).toBe('3,325.00')
    expect(amount(-1200)).toBe('(1,200.00)')
    expect(amount(9999999.99)).toBe('9,999,999.99')
  })

  it('reads what a person types', () => {
    expect(parseAmount('6,480.00')).toBe(6480)
    expect(parseAmount(' $1,140 ')).toBe(1140)
    expect(parseAmount('-1200.5')).toBe(-1200.5)
    expect(parseAmount('(1,200.00)')).toBe(-1200)
    expect(parseAmount('0.01')).toBe(0.01)
  })

  it('reads nothing from what is not an amount in dollars and cents', () => {
    for (const text of ['', '  ', 'abc', '1.005', '12..3', '1e3', '--5', '(5', '5-']) {
      expect(parseAmount(text)).toBeNull()
    }
  })
})
