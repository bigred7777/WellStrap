/*
 * The arithmetic of gauging, the same as the server's so the sheet can show a day's figures while
 * they are typed. The server works in decimals; here everything is done in whole numbers (cents of a
 * barrel, quarters of an inch, ten-thousandths of a barrel per inch) so the results match to the cent.
 */

export interface StrapRow {
  /** Inches. */
  height: number
  barrels: number
  barrelsPerInch: number
}

/** Whole-number division rounded to the nearest, halves away from zero, as a person rounds. */
function divideRounded(numerator: number, denominator: number): number {
  const sign = numerator < 0 ? -1 : 1
  const n = Math.abs(numerator)
  const quotient = Math.floor(n / denominator)
  return (n % denominator) * 2 >= denominator ? sign * (quotient + 1) : sign * quotient
}

const quarters = (inches: number) => Math.round(inches * 4)
const perInch = (factor: number) => Math.round(factor * 10000)

/** A volume in cents of a barrel. */
export const cents = (value: number) => Math.round(value * 100)

/** To the hundredth, halves away from zero. */
export function round2(value: number): number {
  return divideRounded(Math.round(value * 10000), 100) / 100
}

/**
 * The barrels in a tank at a height, in cents. Without a strap table it is the height times the
 * tank's factor. With one, the nearest row at or above the gauge is taken and backed off by that
 * row's barrels per inch; above the top row the top row is added to.
 */
export function tankCents(height: number, barrelsPerInch: number, rows?: StrapRow[] | null): number {
  // One quarter inch at one ten-thousandth of a barrel per inch is 1/40000 barrel, or 1/400 cent.
  if (!rows || rows.length === 0) {
    return divideRounded(quarters(height) * perInch(barrelsPerInch), 400)
  }

  const sorted = [...rows].sort((a, b) => a.height - b.height)
  const row = sorted.find((x) => x.height >= height) ?? sorted[sorted.length - 1]
  return divideRounded(cents(row.barrels) * 400 - (quarters(row.height) - quarters(height)) * perInch(row.barrelsPerInch), 400)
}

export function tankBarrels(height: number, barrelsPerInch: number, rows?: StrapRow[] | null): number {
  return tankCents(height, barrelsPerInch, rows) / 100
}

/**
 * What a tank is taken to have held the day before, in cents, given the last gauge before today
 * (`gap` days back) and today's: the last gauge itself when it was yesterday, otherwise the point one
 * day short of today on the straight line between the two.
 */
export function yesterdayCents(previous: number, today: number, gap: number): number {
  return gap <= 1 ? previous : previous + divideRounded((today - previous) * (gap - 1), gap)
}

/**
 * Today's share, in cents, of a meter volume that built up over `gap` days: equal shares, the last
 * day taking what rounding left over.
 */
export function shareCents(volume: number, gap: number): number {
  return gap <= 1 ? volume : volume - divideRounded(volume, gap) * (gap - 1)
}

/** The parts of one product's daily production. */
export interface ProductParts {
  stock: number
  previousStock: number
  meters: number
  tickets: number
  direct: number
}

/** What was metered, plus what stock grew by, plus what was hauled, plus what was typed in directly. */
export function productTotal(parts: ProductParts): number {
  return (cents(parts.meters) + cents(parts.stock) - cents(parts.previousStock) + cents(parts.tickets) + cents(parts.direct)) / 100
}

/** Whole days from one YYYY-MM-DD date to a later one. */
export function daysBetween(earlier: string, later: string): number {
  return Math.round((Date.parse(`${later}T00:00:00Z`) - Date.parse(`${earlier}T00:00:00Z`)) / 86400000)
}

/** A YYYY-MM-DD date moved by a number of days. */
export function addDays(isoDate: string, days: number): string {
  return new Date(Date.parse(`${isoDate}T00:00:00Z`) + days * 86400000).toISOString().slice(0, 10)
}
