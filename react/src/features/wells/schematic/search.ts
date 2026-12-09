import { todayIso } from '../format'

/** What the schematic's address carries, so a view can be bookmarked or sent to someone. */
export interface SchematicSearch {
  /** The wellbore drawn. Left out: the first. */
  wellbore?: string
  /** The date the well is shown as of. Left out: today. */
  asOf?: string
  /** The depths zoomed to, in feet. Left out: the whole wellbore. */
  from?: number
  to?: number
  /** False to hide closed perforations. Left out: shown. */
  closed?: boolean
  /** 'path' to lay the well along its surveyed path. Left out: drawn straight. */
  view?: 'path'
}

const isoDate = /^\d{4}-\d{2}-\d{2}$/

/** Reads the schematic's state from the page address. Anything unusable is dropped, so an old or hand-edited link still opens. */
export function parseSchematicSearch(raw: Record<string, unknown>): SchematicSearch {
  const search: SchematicSearch = {}

  if (typeof raw.wellbore === 'string' && raw.wellbore.trim() !== '') {
    search.wellbore = raw.wellbore
  }

  // A date that is not a real day, or is after today, is ignored: the well cannot be shown as of tomorrow.
  if (typeof raw.asOf === 'string' && isoDate.test(raw.asOf) && !Number.isNaN(Date.parse(raw.asOf)) && raw.asOf <= todayIso()) {
    search.asOf = raw.asOf
  }

  for (const key of ['from', 'to'] as const) {
    const value = typeof raw[key] === 'string' && raw[key] !== '' ? Number(raw[key]) : raw[key]
    if (typeof value === 'number' && Number.isFinite(value) && value >= 0) {
      search[key] = value
    }
  }

  if (raw.closed === false || raw.closed === 'false') {
    search.closed = false
  }

  if (raw.view === 'path') {
    search.view = 'path'
  }

  return search
}
