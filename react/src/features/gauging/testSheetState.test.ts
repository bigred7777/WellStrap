import { describe, expect, it } from 'vitest'
import { wellTest } from './entryTestData'
import { noTestEdits, readTestSheet, savedTestCells, setTestCell, testCells, testChangeCount, typedRates, type TestEdits } from './testSheetState'
import type { TestSheet, TestSheetRow } from './testsApi'

const row = (n: number, overrides: Partial<TestSheetRow> = {}): TestSheetRow => ({
  completionId: `comp-${n}`,
  wellId: `well-${n}`,
  name: `Mesa Verde Unit ${n}`,
  liftTypeName: 'Rod pump',
  lastDate: null,
  lastOilRate: null,
  lastWaterRate: null,
  lastGasRate: null,
  test: null,
  ...overrides,
})

const sheet = (rows: TestSheetRow[]): TestSheet => ({
  batteryId: 'bat-1', batteryName: 'Mesa Verde Central', routeName: null, date: '2026-12-08', isClosed: false, closedThrough: null,
  canChange: true, version: 'v1', rows,
})

/** Types cells one after another, as a person would. */
function typed(on: TestSheet, cells: [string, string, string][]): TestEdits {
  return cells.reduce((edits, [completionId, field, value]) => {
    const target = on.rows.find((x) => x.completionId === completionId)!
    return setTestCell(edits, target, field as never, value)
  }, noTestEdits)
}

describe('testSheetState', () => {
  const byRates = wellTest('2026-12-08', { completionId: 'comp-2', oilRate: 4.2, waterRate: 12, gasRate: 9, tubingPressure: 45, casingPressure: null, linePressure: null, choke: null })
  const byVolume = wellTest('2026-12-08', {
    completionId: 'comp-3', testHours: 6, oilVolume: 4.5, waterVolume: 1.6, gasVolume: 40, gasInjected: 25, oilRate: 18, waterRate: 6.4, gasRate: 60,
    useForAllocation: false, comments: 'Short',
  })
  const on = sheet([row(1), row(2, { test: byRates }), row(3, { test: byVolume })])

  it('shows a saved test the way it was typed: rates, or volumes with their hours', () => {
    expect(savedTestCells(on.rows[0])).toMatchObject({ hours: '', oil: '', water: '', gas: '', useForAllocation: '1', comments: '' })
    expect(savedTestCells(on.rows[1])).toMatchObject({ hours: '', oil: '4.2', water: '12', gas: '9', tubing: '45', casing: '', useForAllocation: '1' })
    expect(savedTestCells(on.rows[2])).toMatchObject({ hours: '6', oil: '4.5', water: '1.6', gas: '40', gasInjected: '25', useForAllocation: '', comments: 'Short' })
  })

  it('keeps only cells that differ from what is saved', () => {
    let edits = typed(on, [['comp-2', 'oil', '5']])
    expect(testChangeCount(edits)).toBe(1)
    expect(testCells(on.rows[1], edits).oil).toBe('5')
    edits = setTestCell(edits, on.rows[1], 'oil', '4.2')
    expect(edits).toEqual(noTestEdits)
    expect(testChangeCount(edits)).toBe(0)
  })

  it('sends a new test by rates with only what was typed', () => {
    const edits = typed(on, [['comp-1', 'oil', '4.1'], ['comp-1', 'water', '12.5'], ['comp-1', 'tubing', '45'], ['comp-1', 'strokes', '8.5']])
    const { input, problems } = readTestSheet(on, edits)
    expect(problems).toEqual([])
    expect(input).toEqual({
      date: '2026-12-08',
      version: 'v1',
      rows: [
        {
          completionId: 'comp-1', testHours: null, oil: 4.1, water: 12.5, gas: null, gasInjected: null, useForAllocation: true,
          tubingPressure: 45, casingPressure: null, linePressure: null, choke: null, strokesPerMinute: 8.5, strokeLength: null, comments: null,
        },
      ],
    })
  })

  it('sends a whole row when one cell of a saved test changes, and leaves the others out', () => {
    const { input } = readTestSheet(on, typed(on, [['comp-3', 'useForAllocation', '1']]))
    expect(input.rows).toHaveLength(1)
    expect(input.rows[0]).toMatchObject({ completionId: 'comp-3', testHours: 6, oil: 4.5, water: 1.6, gas: 40, gasInjected: 25, useForAllocation: true, comments: 'Short' })
  })

  it('removes a saved test whose row was emptied', () => {
    const cleared = typed(on, [['comp-2', 'oil', ''], ['comp-2', 'water', ''], ['comp-2', 'gas', ''], ['comp-2', 'tubing', '']])
    expect(readTestSheet(on, cleared)).toEqual({ input: { date: '2026-12-08', version: 'v1', rows: [{ completionId: 'comp-2', remove: true }] }, problems: [] })
  })

  it('works out the rates while volumes are typed', () => {
    expect(typedRates({ ...savedTestCells(on.rows[0]), hours: '6', oil: '4.5', water: '1.6', gas: '40', gasInjected: '25' })).toEqual({ oil: 18, water: 6.4, gas: 60 })
    expect(typedRates({ ...savedTestCells(on.rows[0]), oil: '4.5' })).toBeNull()
    expect(typedRates({ ...savedTestCells(on.rows[0]), hours: 'x', oil: '4.5' })).toBeNull()
  })

  it.each([
    [[['comp-1', 'oil', 'abc']], 'oil', 'A number, zero or more.'],
    [[['comp-1', 'oil', '-1']], 'oil', 'A number, zero or more.'],
    [[['comp-1', 'tubing', '45']], 'oil', 'Type oil, water or gas, or empty the row.'],
    [[['comp-1', 'hours', '30']], 'hours', 'With hours, type what was measured, or clear the hours.'],
    [[['comp-1', 'hours', '0'], ['comp-1', 'oil', '4']], 'hours', 'Above 0 and at most 744.'],
    [[['comp-1', 'hours', '745'], ['comp-1', 'oil', '4']], 'hours', 'Above 0 and at most 744.'],
    [[['comp-1', 'oil', '4'], ['comp-1', 'gasInjected', '5']], 'gasInjected', 'Gas injected needs test hours.'],
    [[['comp-1', 'oil', '4'], ['comp-1', 'tubing', '1.5']], 'tubing', 'A whole number, zero or more.'],
    [[['comp-2', 'oil', ''], ['comp-2', 'water', ''], ['comp-2', 'gas', '']], 'oil', 'Type oil, water or gas, or empty the row.'],
  ] as [[string, string, string][], string, string][])('stops a save for %j', (cells, field, message) => {
    const { input, problems } = readTestSheet(on, typed(on, cells))
    expect(problems).toEqual([{ row: cells[0][0], field, message }])
    expect(input.rows).toEqual([])
  })

  it('does not count an untouched allocation tick as something entered', () => {
    // Unticking alone on a row with no test asks for figures; ticking it back leaves nothing to save.
    let edits = typed(on, [['comp-1', 'useForAllocation', '']])
    expect(readTestSheet(on, edits).problems).toHaveLength(1)
    edits = setTestCell(edits, on.rows[0], 'useForAllocation', '1')
    expect(edits).toEqual(noTestEdits)
  })
})
