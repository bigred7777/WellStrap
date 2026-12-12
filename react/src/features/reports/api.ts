import { useQuery } from '@tanstack/react-query'
import { apiDownload, apiFetch } from '@/lib/api/client'

/*
 * Reports. Everything here reads.
 *   GET  /api/app/reports           the reports the user may run
 *   GET  /api/app/reports/choices   what the filters offer
 *   POST /api/app/reports/run       a report for the screen
 *   POST /api/app/reports/download  the same report as an Excel workbook
 */

export const reportGroups = { wells: 1, downhole: 2, wellProduction: 3, batteryProduction: 4, injection: 5, jobCosts: 6, drilling: 7, regulatory: 8 } as const
export type ReportGroupValue = (typeof reportGroups)[keyof typeof reportGroups]

export const reportDates = { none: 0, asOf: 1, day: 2, range: 3, monthRange: 4 } as const
export type ReportDatesValue = (typeof reportDates)[keyof typeof reportDates]

export const columnTypes = { text: 0, date: 1, month: 2, integer: 3, number: 4 } as const
export type ColumnTypeValue = (typeof columnTypes)[keyof typeof columnTypes]

export type FilterName = 'operator' | 'lease' | 'battery' | 'route' | 'foreman' | 'superintendent'

export interface ReportColumn {
  key: string
  label: string
  type: ColumnTypeValue
  decimals: number
  total: boolean
}

export interface ReportInfo {
  key: string
  group: ReportGroupValue
  title: string
  description: string
  dates: ReportDatesValue
  filters: FilterName[]
  needsWell: boolean
  /** What `recordId` must name, when the report is about one record of the well: "string". */
  needsRecord: string | null
  optionLabel: string | null
  options: { value: string; label: string; dates: ReportDatesValue }[]
  /** What the rows are grouped by; null when they are not. */
  groupLabel: string | null
  columns: ReportColumn[]
}

export type Cell = string | number | boolean | null

export interface ReportGroupRows {
  heading: string | null
  rows: { cells: Cell[]; note: string | null }[]
  subtotals: Cell[] | null
  rowCount: number
}

export interface ReportResult {
  info: ReportInfo
  /** The moment it was run, in UTC. */
  ranAt: string
  /** That moment in the organization's zone, with the zone's short name: "Dec 9, 2026 5:44 PM CST". */
  ranAtText: string
  dates: ReportDatesValue
  from: string | null
  to: string | null
  filtersText: string
  /** What a reader has to know to trust the totals. Absent from a server older than the reports that say anything. */
  notes?: string[]
  groups: ReportGroupRows[]
  totals: Cell[] | null
  rowCount: number
  shownCount: number
  cutOff: boolean
  /** Set when the report is a sheet about one thing rather than a list. */
  sheet?: ReportSheet | null
}

export interface ReportSheet {
  heading: string
  subheading: string | null
  facts: { label: string; value: string | null }[]
  /** In order. A section's rows are the group with the same heading; `emptyText` says what to show when it has none. */
  sections: { title: string; emptyText: string | null }[]
}

export interface Choice {
  id: string
  name: string
}

export interface ReportChoices {
  operators: Choice[]
  leases: Choice[]
  batteries: Choice[]
  routes: Choice[]
  foremen: Choice[]
  superintendents: Choice[]
}

/** What a report is asked for. Things left out are not sent. */
export interface ReportInput {
  key: string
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
}

const base = '/api/app/reports'

export function useReports() {
  return useQuery({ queryKey: ['reports', 'list'], queryFn: () => apiFetch<ReportInfo[]>(base) })
}

export function useReportChoices() {
  return useQuery({ queryKey: ['reports', 'choices'], queryFn: () => apiFetch<ReportChoices>(`${base}/choices`) })
}

/** Runs a report. Nothing is asked of the server until there is an input: a report runs when the user says so. */
export function useReportRun(input: ReportInput | null) {
  return useQuery({
    queryKey: ['reports', 'run', input],
    queryFn: () => apiFetch<ReportResult>(`${base}/run`, { method: 'POST', body: input }),
    enabled: input !== null,
    // A report is what it was when it was run; it is run again by choosing Run.
    staleTime: Infinity,
    retry: false,
  })
}

/** Asks for the report as a workbook and hands it to the browser to save, under the name the server gave it. */
export async function downloadReport(input: ReportInput) {
  const { blob, fileName } = await apiDownload(`${base}/download`, { method: 'POST', body: input })
  const url = URL.createObjectURL(blob)
  const link = document.createElement('a')
  link.href = url
  link.download = fileName ?? 'Report.xlsx'
  document.body.appendChild(link)
  link.click()
  link.remove()
  URL.revokeObjectURL(url)
}
