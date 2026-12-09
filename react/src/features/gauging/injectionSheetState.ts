import type { InjectionSheet, InjectionSheetRow, SaveInjectionSheet } from './injectionApi'
import { cents, daysBetween, shareCents } from './math'
import { withCell, type Problem } from './sheetState'

/*
 * What is typed on the injection sheet. As on the gauging sheet, the sheet from the server is never
 * changed; typing is kept beside it as edits, cell by cell, and a cell typed back to what was saved
 * stops being an edit.
 */

export interface InjectionCells {
  reading: string
  adjustment: string
  tubing: string
  casing: string
  comments: string
}

/** Changed cells by meter. */
export type InjectionEdits = Record<string, Partial<InjectionCells>>

export const noInjectionEdits: InjectionEdits = {}

/** A meter is a completion and a product. */
export const rowKey = (row: Pick<InjectionSheetRow, 'completionId' | 'product'>) => `${row.completionId}:${row.product}`

const text = (value: number | string | null | undefined) => (value === null || value === undefined ? '' : String(value))

export function savedInjectionCells(row: InjectionSheetRow): InjectionCells {
  return {
    reading: text(row.reading),
    // A zero adjustment reads better as an empty cell.
    adjustment: row.adjustment ? String(row.adjustment) : '',
    tubing: text(row.tubingPressure),
    casing: text(row.casingPressure),
    comments: row.comments ?? '',
  }
}

export const injectionCells = (row: InjectionSheetRow, edits: InjectionEdits): InjectionCells => ({ ...savedInjectionCells(row), ...edits[rowKey(row)] })

export function setInjectionCell(edits: InjectionEdits, row: InjectionSheetRow, name: keyof InjectionCells, value: string): InjectionEdits {
  const key = rowKey(row)
  const cells = withCell(edits[key] ?? {}, savedInjectionCells(row), name, value)
  const { [key]: _, ...others } = edits
  return Object.keys(cells).length === 0 ? others : { ...others, [key]: cells }
}

export const injectionChangeCount = (edits: InjectionEdits) => Object.keys(edits).length

/** A typed number: null for an empty cell, NaN for something that is not a number. Commas are allowed, as readings are long. */
function typedNumber(value: string): number | null {
  const trimmed = value.trim().replace(/,/g, '')
  return trimmed === '' ? null : /^-?(\d+(\.\d*)?|\.\d+)$/.test(trimmed) ? Number(trimmed) : Number.NaN
}

export interface TypedInjection {
  /** What the day gets: the whole difference, or its even share of a gap. */
  volume: number
  /** Days since the meter's last reading; more than one means the volume is an estimate. */
  days: number
  /** The whole difference since the last reading. */
  total: number
}

/**
 * What a typed reading would add, by the server's rule: the reading less the meter's last one, plus
 * the adjustment, shared evenly over the days since. A meter's first reading counts for nothing but
 * its adjustment. Null while there is no usable reading.
 */
export function typedInjection(row: InjectionSheetRow, cells: InjectionCells, date: string): TypedInjection | null {
  const reading = typedNumber(cells.reading)
  const adjustment = typedNumber(cells.adjustment) ?? 0
  if (reading === null || Number.isNaN(reading) || Number.isNaN(adjustment)) {
    return null
  }

  if (row.lastDate === null || row.lastReading === null) {
    return { volume: adjustment, days: 1, total: adjustment }
  }

  const total = cents(reading) - cents(row.lastReading) + cents(adjustment)
  const days = Math.max(daysBetween(row.lastDate, date), 1)
  return { volume: shareCents(total, days) / 100, days, total: total / 100 }
}

/**
 * What a save would send, and the cells that stand in its way. Only meters that differ from what is
 * saved are sent, each whole; one whose reading was emptied is sent for removal.
 */
export function readInjectionSheet(sheet: InjectionSheet, edits: InjectionEdits): { input: SaveInjectionSheet; problems: Problem[] } {
  const input: SaveInjectionSheet = { date: sheet.date, version: sheet.version, rows: [] }
  const problems: Problem[] = []

  for (const row of sheet.rows) {
    const key = rowKey(row)
    if (!edits[key]) {
      continue
    }

    const cells = injectionCells(row, edits)
    const meter = { completionId: row.completionId, product: row.product }
    if (cells.reading.trim() === '') {
      if (row.reading !== null) {
        input.rows.push({ ...meter, remove: true })
      } else {
        problems.push({ row: key, field: 'reading', message: 'Give the reading, or clear the rest of the row.' })
      }

      continue
    }

    const found: Problem[] = []
    const reading = typedNumber(cells.reading)
    const adjustment = typedNumber(cells.adjustment) ?? 0
    if (reading === null || Number.isNaN(reading) || reading < 0) {
      found.push({ row: key, field: 'reading', message: 'A number, zero or more.' })
    }

    if (Number.isNaN(adjustment)) {
      found.push({ row: key, field: 'adjustment', message: 'A number.' })
    }

    for (const field of ['tubing', 'casing'] as const) {
      const value = typedNumber(cells[field])
      if (value !== null && (!Number.isInteger(value) || value < 0)) {
        found.push({ row: key, field, message: 'A whole number, zero or more.' })
      }
    }

    if (found.length > 0) {
      problems.push(...found)
      continue
    }

    input.rows.push({
      ...meter,
      reading,
      adjustment,
      tubingPressure: typedNumber(cells.tubing),
      casingPressure: typedNumber(cells.casing),
      comments: cells.comments.trim() || null,
    })
  }

  return { input, problems }
}
