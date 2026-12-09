import { withCell, type Problem } from './sheetState'
import { maxTestHours, testRates, type Rates } from './testRates'
import type { SaveTestRow, SaveTestSheet, TestSheet, TestSheetRow } from './testsApi'

/*
 * What is typed on a test sheet. As on the gauging sheet, the sheet from the server is never changed;
 * typing is kept beside it as edits, cell by cell, and a cell typed back to what was saved stops
 * being an edit.
 */

/** A row's cells as text. The allocation tick is '1' when ticked and '' when not. */
export interface TestCells {
  hours: string
  oil: string
  water: string
  gas: string
  gasInjected: string
  tubing: string
  casing: string
  line: string
  choke: string
  strokes: string
  strokeLength: string
  useForAllocation: string
  comments: string
}

/** Changed cells by completion. */
export type TestEdits = Record<string, Partial<TestCells>>

export const noTestEdits: TestEdits = {}

const text = (value: number | string | null | undefined) => (value === null || value === undefined ? '' : String(value))

/** A row as saved: empty when the completion has no test that day, otherwise the test as it was typed. */
export function savedTestCells(row: TestSheetRow): TestCells {
  const test = row.test
  if (!test) {
    return {
      hours: '', oil: '', water: '', gas: '', gasInjected: '', tubing: '', casing: '', line: '', choke: '', strokes: '', strokeLength: '',
      useForAllocation: '1', comments: '',
    }
  }

  const byVolume = test.testHours !== null
  return {
    hours: text(test.testHours),
    oil: text(byVolume ? test.oilVolume : test.oilRate),
    water: text(byVolume ? test.waterVolume : test.waterRate),
    gas: text(byVolume ? test.gasVolume : test.gasRate),
    gasInjected: text(test.gasInjected),
    tubing: text(test.tubingPressure),
    casing: text(test.casingPressure),
    line: text(test.linePressure),
    choke: test.choke ?? '',
    strokes: text(test.strokesPerMinute),
    strokeLength: text(test.strokeLength),
    useForAllocation: test.useForAllocation ? '1' : '',
    comments: test.comments ?? '',
  }
}

export const testCells = (row: TestSheetRow, edits: TestEdits): TestCells => ({ ...savedTestCells(row), ...edits[row.completionId] })

export function setTestCell(edits: TestEdits, row: TestSheetRow, name: keyof TestCells, value: string): TestEdits {
  const cells = withCell(edits[row.completionId] ?? {}, savedTestCells(row), name, value)
  const { [row.completionId]: _, ...others } = edits
  return Object.keys(cells).length === 0 ? others : { ...others, [row.completionId]: cells }
}

/** Empties a row: every cell blank, which removes its test when it has one. */
export function clearTestRow(edits: TestEdits, row: TestSheetRow): TestEdits {
  const blank = savedTestCells({ ...row, test: null })
  return (Object.keys(blank) as (keyof TestCells)[]).reduce((next, name) => setTestCell(next, row, name, blank[name]), edits)
}

export const testChangeCount = (edits: TestEdits) => Object.keys(edits).length

/** A typed number: null for an empty cell, NaN for something that is not a number. */
function typedNumber(value: string): number | null {
  const trimmed = value.trim()
  return trimmed === '' ? null : /^-?\d*\.?\d+$|^-?\d+\.$/.test(trimmed) ? Number(trimmed) : Number.NaN
}

/** The daily rates of a row typed as volumes over hours; null when typed as rates or the hours cannot be used. */
export function typedRates(cells: TestCells): Rates | null {
  const hours = typedNumber(cells.hours)
  const [oil, water, gas, injected] = [cells.oil, cells.water, cells.gas, cells.gasInjected].map(typedNumber)
  if (hours === null || [oil, water, gas, injected].some((x) => Number.isNaN(x))) {
    return null
  }

  return testRates(hours, oil, water, gas, injected)
}

const figures: [keyof TestCells, 'number' | 'whole'][] = [
  ['oil', 'number'], ['water', 'number'], ['gas', 'number'], ['gasInjected', 'number'], ['tubing', 'whole'], ['casing', 'whole'],
  ['line', 'whole'], ['strokes', 'number'], ['strokeLength', 'number'],
]

/**
 * What a save would send, and the cells that stand in its way. Only rows that differ from what is
 * saved are sent, each whole; a row with a test whose cells were all emptied is sent for removal.
 */
export function readTestSheet(sheet: TestSheet, edits: TestEdits): { input: SaveTestSheet; problems: Problem[] } {
  const input: SaveTestSheet = { date: sheet.date, version: sheet.version, rows: [] }
  const problems: Problem[] = []

  for (const row of sheet.rows) {
    if (!edits[row.completionId]) {
      continue
    }

    const id = row.completionId
    const cells = testCells(row, edits)
    const { useForAllocation, ...typed } = cells
    if (Object.values(typed).every((x) => x.trim() === '')) {
      if (row.test) {
        input.rows.push({ completionId: id, remove: true })
      } else {
        // Only the tick was touched on a row with nothing in it.
        problems.push({ row: id, field: 'oil', message: 'Type oil, water or gas, or empty the row.' })
      }

      continue
    }

    const found: Problem[] = []
    const add = (field: keyof TestCells, message: string) => found.push({ row: id, field, message })
    for (const [field, kind] of figures) {
      const value = typedNumber(cells[field])
      if (value !== null && (Number.isNaN(value) || value < 0)) {
        add(field, 'A number, zero or more.')
      } else if (value !== null && kind === 'whole' && !Number.isInteger(value)) {
        add(field, 'A whole number, zero or more.')
      }
    }

    const hours = typedNumber(cells.hours)
    const measured = [cells.oil, cells.water, cells.gas].some((x) => x.trim() !== '')
    if (hours !== null && (Number.isNaN(hours) || hours <= 0 || hours > maxTestHours)) {
      add('hours', `Above 0 and at most ${maxTestHours}.`)
    } else if (hours !== null && !measured) {
      add('hours', 'With hours, type what was measured, or clear the hours.')
    } else if (!measured) {
      add('oil', 'Type oil, water or gas, or empty the row.')
    }

    if (hours === null && (typedNumber(cells.gasInjected) ?? 0) > 0) {
      add('gasInjected', 'Gas injected needs test hours.')
    }

    if (found.length > 0) {
      problems.push(...found)
      continue
    }

    const sent: SaveTestRow = {
      completionId: id,
      testHours: hours,
      oil: typedNumber(cells.oil),
      water: typedNumber(cells.water),
      gas: typedNumber(cells.gas),
      gasInjected: typedNumber(cells.gasInjected),
      useForAllocation: useForAllocation === '1',
      tubingPressure: typedNumber(cells.tubing),
      casingPressure: typedNumber(cells.casing),
      linePressure: typedNumber(cells.line),
      choke: cells.choke.trim() || null,
      strokesPerMinute: typedNumber(cells.strokes),
      strokeLength: typedNumber(cells.strokeLength),
      comments: cells.comments.trim() || null,
    }
    input.rows.push(sent)
  }

  return { input, problems }
}
