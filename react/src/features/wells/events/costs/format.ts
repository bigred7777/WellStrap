const cents = new Intl.NumberFormat('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 })

/** A line's amount: "3,325.00", and a credit in parentheses, "(1,200.00)". */
export function amount(value: number): string {
  return value < 0 ? `(${cents.format(-value)})` : cents.format(value)
}

/** A total: "$13,620.00", and a credit as "($1,200.00)". */
export function money(value: number): string {
  return value < 0 ? `($${cents.format(-value)})` : `$${cents.format(value)}`
}

/** An amount as it is put back into a box to be changed: "1140.00", "-1200.00". */
export function amountForInput(value: number | null | undefined): string {
  return value == null ? '' : value.toFixed(2)
}

export const maxAmount = 9_999_999.99

/**
 * What a person typed as an amount, in dollars and cents. Commas, a dollar sign and the parentheses of
 * a credit are understood. Null for anything else: nothing is rounded or guessed.
 */
export function parseAmount(text: string): number | null {
  let t = text.trim()
  let negative = false
  if (/^\(.*\)$/.test(t)) {
    negative = true
    t = t.slice(1, -1).trim()
  }

  const match = /^(-)?\$?(\d{1,3}(,\d{3})+|\d+)?(\.\d{0,2})?$/.exec(t)
  if (!match || (match[2] === undefined && (match[4] === undefined || match[4] === '.'))) {
    return null
  }

  const value = Number(`${match[2]?.replace(/,/g, '') ?? '0'}${match[4] && match[4] !== '.' ? match[4] : ''}`)
  return (negative ? -1 : 1) * (match[1] ? -1 : 1) * value
}

/** Why a typed amount cannot be a cost, in words; or the amount. */
export function readAmount(text: string, what: 'cost' | 'AFE amount' = 'cost'): { value: number } | { problem: string } {
  const value = parseAmount(text)
  if (value == null) {
    return { problem: 'An amount is in dollars and cents, like 1,250.00.' }
  }

  if (value === 0) {
    return { problem: what === 'cost' ? 'A cost cannot be zero.' : 'An AFE amount is more than zero.' }
  }

  if (what !== 'cost' && value < 0) {
    return { problem: 'An AFE amount is more than zero.' }
  }

  if (Math.abs(value) > maxAmount) {
    return { problem: 'An amount is at most 9,999,999.99.' }
  }

  return { value }
}
