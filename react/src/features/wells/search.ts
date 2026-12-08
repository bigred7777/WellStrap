import { sortFields, type SortField, type WellQuery } from './api'

const textKeys = ['filter', 'operatorId', 'statusId', 'classId', 'liftTypeId', 'routeId', 'foremanId', 'state'] as const

/**
 * Reads the well list's state from the page address. Anything unrecognised is dropped,
 * so a hand-edited or out-of-date link still opens the list.
 */
export function parseWellSearch(raw: Record<string, unknown>): WellQuery {
  const query: WellQuery = {}

  for (const key of textKeys) {
    const value = raw[key]
    if ((typeof value === 'string' || typeof value === 'number') && String(value).trim() !== '') {
      query[key] = String(value)
    }
  }

  if (typeof raw.sort === 'string') {
    const [field, direction] = raw.sort.split(' ')
    if ((sortFields as readonly string[]).includes(field)) {
      query.sort = direction === 'desc' ? `${field} desc` : field
    }
  }

  const page = Number(raw.page)
  if (Number.isInteger(page) && page > 0) {
    query.page = page
  }

  return query
}

/** The sort that results from clicking a column heading: ascending first, descending on the second click. */
export function nextSort(current: string | undefined, field: SortField): string {
  return current === field ? `${field} desc` : field
}

export function hasFilters(query: WellQuery): boolean {
  return textKeys.some((key) => query[key] !== undefined)
}
