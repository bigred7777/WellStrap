import { describe, expect, it } from 'vitest'
import type { InjectionSheet, InjectionSheetRow } from './injectionApi'
import {
  injectionCells, injectionChangeCount, noInjectionEdits, readInjectionSheet, rowKey, savedInjectionCells, setInjectionCell, typedInjection,
  type InjectionEdits,
} from './injectionSheetState'

const row = (n: number, overrides: Partial<InjectionSheetRow> = {}): InjectionSheetRow => ({
  completionId: `comp-${n}`,
  wellId: `well-${n}`,
  name: `Mesa Verde Unit ${n}`,
  product: 1,
  routeId: 'route-n',
  routeName: 'North route',
  closedThrough: null,
  canChange: true,
  lastDate: '2026-12-07',
  lastReading: 96410,
  reading: null,
  adjustment: null,
  tubingPressure: null,
  casingPressure: null,
  comments: null,
  volume: null,
  isEstimated: false,
  ...overrides,
})

const sheet = (rows: InjectionSheetRow[]): InjectionSheet => ({ date: '2026-12-08', canEnter: true, version: 'v1', rows })

function typed(on: InjectionSheet, cells: [number, string, string][]): InjectionEdits {
  return cells.reduce((edits, [index, field, value]) => setInjectionCell(edits, on.rows[index], field as never, value), noInjectionEdits)
}

describe('injectionSheetState', () => {
  const read = row(2, { reading: 96702, adjustment: 0, tubingPressure: 1240, casingPressure: 15, volume: 292 })
  const on = sheet([row(1), read, row(2, { product: 3, lastReading: 20118 }), row(3, { lastDate: '2026-12-04', lastReading: 1204330 }), row(4, { lastDate: null, lastReading: null })])

  it('shows a saved reading as text, with a zero adjustment left empty', () => {
    expect(savedInjectionCells(on.rows[0])).toEqual({ reading: '', adjustment: '', tubing: '', casing: '', comments: '' })
    expect(savedInjectionCells(read)).toEqual({ reading: '96702', adjustment: '', tubing: '1240', casing: '15', comments: '' })
  })

  it('keeps the two meters of one well apart, and only cells that differ from what is saved', () => {
    expect(rowKey(on.rows[1])).not.toBe(rowKey(on.rows[2]))
    let edits = typed(on, [[2, 'reading', '20530']])
    expect(injectionCells(on.rows[1], edits).reading).toBe('96702')
    expect(injectionCells(on.rows[2], edits).reading).toBe('20530')
    expect(injectionChangeCount(edits)).toBe(1)
    edits = setInjectionCell(edits, on.rows[2], 'reading', '')
    expect(edits).toEqual(noInjectionEdits)
  })

  it('works out what a typed reading adds', () => {
    const cells = (index: number, reading: string, adjustment = '') => ({ ...savedInjectionCells(on.rows[index]), reading, adjustment })
    // Read yesterday: the difference is today's.
    expect(typedInjection(on.rows[0], cells(0, '96702'), on.date)).toEqual({ volume: 292, days: 1, total: 292 })
    // Not read for four days: shared out evenly.
    expect(typedInjection(on.rows[3], cells(3, '1205530'), on.date)).toEqual({ volume: 300, days: 4, total: 1200 })
    // A new meter, with the old one's last reading as the adjustment.
    expect(typedInjection(on.rows[0], cells(0, '210', '96410'), on.date)).toEqual({ volume: 210, days: 1, total: 210 })
    // A new meter and nobody said so.
    expect(typedInjection(on.rows[0], cells(0, '340'), on.date)).toEqual({ volume: -96070, days: 1, total: -96070 })
    // The first reading of a meter counts for nothing but its adjustment.
    expect(typedInjection(on.rows[4], cells(4, '500'), on.date)).toEqual({ volume: 0, days: 1, total: 0 })
    expect(typedInjection(on.rows[4], cells(4, '500', '40'), on.date)).toEqual({ volume: 40, days: 1, total: 40 })
    // Nothing, or nonsense, adds nothing.
    expect(typedInjection(on.rows[0], cells(0, ''), on.date)).toBeNull()
    expect(typedInjection(on.rows[0], cells(0, 'abc'), on.date)).toBeNull()
  })

  it('sends only the rows that changed, each whole', () => {
    const edits = typed(on, [[0, 'reading', '96702'], [0, 'tubing', '1180'], [1, 'comments', 'Checked']])
    expect(readInjectionSheet(on, edits)).toEqual({
      problems: [],
      input: {
        date: '2026-12-08',
        version: 'v1',
        rows: [
          { completionId: 'comp-1', product: 1, reading: 96702, adjustment: 0, tubingPressure: 1180, casingPressure: null, comments: null },
          { completionId: 'comp-2', product: 1, reading: 96702, adjustment: 0, tubingPressure: 1240, casingPressure: 15, comments: 'Checked' },
        ],
      },
    })
  })

  it('removes a saved reading whose cell was emptied', () => {
    expect(readInjectionSheet(on, typed(on, [[1, 'reading', '']])).input.rows).toEqual([{ completionId: 'comp-2', product: 1, remove: true }])
  })

  it.each([
    [[[0, 'reading', 'abc']], 'reading', 'A number, zero or more.'],
    [[[0, 'reading', '-5']], 'reading', 'A number, zero or more.'],
    [[[0, 'tubing', '1180']], 'reading', 'Give the reading, or clear the rest of the row.'],
    [[[0, 'reading', '5'], [0, 'adjustment', 'x']], 'adjustment', 'A number.'],
    [[[0, 'reading', '5'], [0, 'casing', '-1']], 'casing', 'A whole number, zero or more.'],
    [[[0, 'reading', '5'], [0, 'tubing', '1.5']], 'tubing', 'A whole number, zero or more.'],
  ] as [[number, string, string][], string, string][])('stops a save for %j', (cells, field, message) => {
    const { input, problems } = readInjectionSheet(on, typed(on, cells))
    expect(problems).toEqual([{ row: rowKey(on.rows[0]), field, message }])
    expect(input.rows).toEqual([])
  })

  it('accepts a negative adjustment', () => {
    const { input, problems } = readInjectionSheet(on, typed(on, [[0, 'reading', '96702'], [0, 'adjustment', '-12.5']]))
    expect(problems).toEqual([])
    expect(input.rows[0].adjustment).toBe(-12.5)
  })
})
