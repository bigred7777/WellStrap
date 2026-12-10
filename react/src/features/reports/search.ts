/** What a report's address holds: the choices it was last run with, so it can be bookmarked or sent to someone. */
export interface ReportSearch {
  from?: string
  to?: string
  operatorId?: string
  leaseId?: string
  batteryId?: string
  routeId?: string
  foremanId?: string
  superintendentId?: string
  wellId?: string
  recordId?: string
  option?: string
  /** 1 when the report has been run with these choices; opening such an address runs it. */
  run?: 1
}

export const textKeys = ['operatorId', 'leaseId', 'batteryId', 'routeId', 'foremanId', 'superintendentId', 'wellId', 'recordId', 'option'] as const

function isDate(value: unknown): value is string {
  return typeof value === 'string' && /^\d{4}-\d{2}-\d{2}$/.test(value) && !Number.isNaN(Date.parse(`${value}T00:00:00Z`)) && new Date(`${value}T00:00:00Z`).toISOString().startsWith(value)
}

export function parseReportSearch(raw: Record<string, unknown>): ReportSearch {
  const search: ReportSearch = {}
  if (isDate(raw.from)) {
    search.from = raw.from
  }

  if (isDate(raw.to)) {
    search.to = raw.to
  }

  for (const key of textKeys) {
    const value = raw[key]
    if (typeof value === 'string' && value !== '') {
      search[key] = value
    }
  }

  if (raw.run === 1 || raw.run === '1') {
    search.run = 1
  }

  return search
}
