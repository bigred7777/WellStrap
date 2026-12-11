/**
 * The monthly regulatory statement, as /api/app/regulatory serves it. Everything here reads.
 *   GET /month?year=&month=&operatorId=   the month: its lines, totals and what is not ready
 *   GET /file?year=&month=&operatorId=    the same month as a comma-separated file
 * Both need Reports and Production.
 */
import { useQuery } from '@tanstack/react-query'
import { apiDownload, apiFetch } from '@/lib/api/client'
import { isMonth } from '@/features/production/month'
import type { DispositionCode, DispositionProduct } from '@/features/setup/dispositionCodes'

export const lineKinds = { id: 1, noId: 2, notAllocated: 3 } as const
export type LineKind = (typeof lineKinds)[keyof typeof lineKinds]

export const dispositionSources = { meter: 1, ticket: 2, directEntry: 3 } as const
export const noCodeReasons = { meterHasNoType: 1, typeHasNoCode: 2, ticketHasNoDisposition: 3, dispositionHasNoCode: 4, noCodeTakesDirectEntry: 5 } as const
export type NoCodeReason = (typeof noCodeReasons)[keyof typeof noCodeReasons]

/** Whole barrels and MCF. */
export interface RegulatoryFigures {
  oilOpening: number
  oilProduction: number
  oilDispositions: number
  oilNoCode: number
  oilClosing: number
  gasProduction: number
  gasDispositions: number
  gasNoCode: number
}

export interface RegulatoryDisposition {
  product: DispositionProduct
  codeId: string | null
  meters: number
  tickets: number
  direct: number
  total: number
}

/** A month of one regulatory ID on one battery. */
export interface RegulatoryLine extends RegulatoryFigures {
  kind: LineKind
  district: string | null
  regulatoryId: string | null
  label: string
  className: string | null
  batteryId: string
  batteryName: string
  comminglePermit: string | null
  dispositions: RegulatoryDisposition[]
}

export interface BatteryDays {
  batteryId: string
  batteryName: string
  /** YYYY-MM-DD, oldest first. */
  dates: string[]
}

export interface NoCodeVolume {
  batteryId: string
  batteryName: string
  product: DispositionProduct
  source: number
  reason: NoCodeReason
  /** The meter, the meter type or the ticket disposition that has no code. */
  label: string
  volume: number
}

export interface RegulatoryMonth {
  year: number
  month: number
  lines: RegulatoryLine[]
  /** Each the rounding of the sum, so it can differ by one from the lines added up. */
  totals: RegulatoryFigures
  checks: { daysNotClosed: BatteryDays[]; noCode: NoCodeVolume[]; noId: { wellId: string; wellName: string }[]; daysNotAllocated: BatteryDays[] }
  isPartial: boolean
  codes: DispositionCode[]
}

/** What the page's address holds: the month shown, and the operator when one is chosen. */
export interface RegulatorySearch {
  month?: string
  operatorId?: string
}

export function parseRegulatorySearch(raw: Record<string, unknown>): RegulatorySearch {
  const search: RegulatorySearch = {}
  if (isMonth(raw.month)) {
    search.month = raw.month
  }

  if (typeof raw.operatorId === 'string' && raw.operatorId !== '') {
    search.operatorId = raw.operatorId
  }

  return search
}

function query(month: string, operatorId: string | undefined) {
  const [year, index] = month.split('-').map(Number)
  return `?year=${year}&month=${index}${operatorId ? `&operatorId=${encodeURIComponent(operatorId)}` : ''}`
}

export function useRegulatoryMonth(month: string, operatorId: string | undefined, enabled = true) {
  return useQuery({
    queryKey: ['regulatory', 'month', month, operatorId ?? null],
    queryFn: () => apiFetch<RegulatoryMonth>(`/api/app/regulatory/month${query(month, operatorId)}`),
    enabled,
  })
}

/** Asks for the month's file and hands it to the browser to save, under the name the server gave it. */
export async function downloadRegulatoryFile(month: string, operatorId: string | undefined) {
  const { blob, fileName } = await apiDownload(`/api/app/regulatory/file${query(month, operatorId)}`)
  const url = URL.createObjectURL(blob)
  const link = document.createElement('a')
  link.href = url
  link.download = fileName ?? `regulatory-${month}.csv`
  document.body.appendChild(link)
  link.click()
  link.remove()
  URL.revokeObjectURL(url)
}
