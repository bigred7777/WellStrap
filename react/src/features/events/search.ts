import { eventCategories, eventViews, type EventCategory, type EventListQuery, type EventView } from '@/features/wells/events/api'

function isDate(value: unknown): value is string {
  return typeof value === 'string' && /^\d{4}-\d{2}-\d{2}$/.test(value) && new Date(`${value}T00:00:00Z`).toISOString().startsWith(value)
}

function safeDate(value: unknown): value is string {
  try {
    return isDate(value)
  } catch {
    return false
  }
}

/**
 * Reads what the Events page lists from its address. Anything unrecognised is dropped, so a hand-edited
 * or out-of-date link still opens the page, on the wells that are down now.
 */
export function parseEventsSearch(raw: Record<string, unknown>): EventListQuery {
  const view = Object.values(eventViews).includes(Number(raw.view) as EventView) ? (Number(raw.view) as EventView) : eventViews.downNow
  const query: EventListQuery = { view, page: 0 }

  if (Object.values(eventCategories).includes(Number(raw.category) as EventCategory)) {
    query.category = Number(raw.category) as EventCategory
  }

  for (const key of ['reasonId', 'leaseId', 'routeId'] as const) {
    const value = raw[key]
    if (typeof value === 'string' && value !== '') {
      query[key] = value
    }
  }

  // Dates only mean something when every event is listed.
  if (view === eventViews.all) {
    if (safeDate(raw.from)) {
      query.from = raw.from
    }

    if (safeDate(raw.to)) {
      query.to = raw.to
    }
  }

  const page = Number(raw.page)
  if (Number.isInteger(page) && page > 0) {
    query.page = page
  }

  return query
}

/** What goes in the address: the choices, without the ones that are as the page opens. */
export function toEventsSearch(query: EventListQuery): Record<string, unknown> {
  const { view, page, ...rest } = query
  return {
    ...(view !== eventViews.downNow ? { view } : {}),
    ...Object.fromEntries(Object.entries(rest).filter(([, value]) => value !== undefined && value !== '')),
    ...(page > 0 ? { page } : {}),
  }
}
