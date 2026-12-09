import { todayIso } from '@/features/wells/format'

export interface GaugingSearch {
  /** The day shown, YYYY-MM-DD. Left out for today. */
  date?: string
  /** A route's id, or "none" for batteries without a route. */
  route?: string
  filter?: string
}

/** True for a real calendar date written YYYY-MM-DD. */
export function isIsoDate(value: unknown): value is string {
  if (typeof value !== 'string' || !/^\d{4}-\d{2}-\d{2}$/.test(value)) {
    return false
  }

  const time = Date.parse(`${value}T00:00:00Z`)
  return !Number.isNaN(time) && new Date(time).toISOString().slice(0, 10) === value
}

/**
 * Reads the gauging list's state from the page address. Anything unrecognised is dropped, and so is
 * a date after today: nothing can be gauged tomorrow.
 */
export function parseGaugingSearch(raw: Record<string, unknown>): GaugingSearch {
  const search: GaugingSearch = {}
  const today = todayIso()
  if (isIsoDate(raw.date) && raw.date < today) {
    search.date = raw.date
  }

  for (const key of ['route', 'filter'] as const) {
    const value = raw[key]
    if ((typeof value === 'string' || typeof value === 'number') && String(value).trim() !== '') {
      search[key] = String(value)
    }
  }

  return search
}
