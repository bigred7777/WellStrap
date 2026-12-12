import { tenantNow } from '@/lib/tenantTime'

/* Months as the production views pass them around: "2026-12". */

/** The month it is now in the organization's time zone: the month today's date falls in. */
export function thisMonth(): string {
  return tenantNow().date.slice(0, 7)
}

/** True for a real month written YYYY-MM. */
export function isMonth(value: unknown): value is string {
  return typeof value === 'string' && /^\d{4}-(0[1-9]|1[0-2])$/.test(value)
}

/** The month a YYYY-MM-DD date falls in. */
export const monthOf = (isoDate: string) => isoDate.slice(0, 7)

export function addMonths(month: string, count: number): string {
  const [year, index] = month.split('-').map(Number)
  const total = year * 12 + (index - 1) + count
  return `${Math.floor(total / 12)}-${String((total % 12) + 1).padStart(2, '0')}`
}

const long = new Intl.DateTimeFormat('en-US', { month: 'long', year: 'numeric', timeZone: 'UTC' })
const short = new Intl.DateTimeFormat('en-US', { month: 'long', timeZone: 'UTC' })

/** "December 2026", or just "December". */
export function monthLabel(month: string, length: 'long' | 'short' = 'long'): string {
  return (length === 'long' ? long : short).format(new Date(`${month}-01T00:00:00Z`))
}

/** Every day of the month, as YYYY-MM-DD. */
export function monthDays(month: string): string[] {
  const [year, index] = month.split('-').map(Number)
  const count = new Date(Date.UTC(year, index, 0)).getUTCDate()
  return Array.from({ length: count }, (_, i) => `${month}-${String(i + 1).padStart(2, '0')}`)
}

export interface ProductionSearch {
  /** The month shown. Left out for this month. */
  month?: string
  /** A route's id, or "none" for batteries without a route. */
  route?: string
}

/** Reads the production list's state from the page address. Anything unrecognised is dropped, and so is a month that has not come. */
export function parseProductionSearch(raw: Record<string, unknown>): ProductionSearch {
  const search: ProductionSearch = {}
  if (isMonth(raw.month) && raw.month < thisMonth()) {
    search.month = raw.month
  }

  if ((typeof raw.route === 'string' || typeof raw.route === 'number') && String(raw.route).trim() !== '') {
    search.route = String(raw.route)
  }

  return search
}
