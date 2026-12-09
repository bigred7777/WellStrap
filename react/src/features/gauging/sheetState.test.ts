import { describe, expect, it } from 'vitest'
import type { Sheet } from './api'
import {
  changeCount,
  changes,
  isDirty,
  liveProduction,
  newTicket,
  noEdits,
  readSheet,
  savedTank,
  tankCells,
  ticketRows,
  withCell,
  type SheetEdits,
} from './sheetState'
import { production, sheet, sheetMeter, sheetTank, sheetTicket } from './testData'

const edits = (overrides: Partial<SheetEdits>): SheetEdits => ({ ...noEdits, ...overrides })

/** The sheet of the mockup once Dec 8 has been saved. */
const saved = (): Sheet =>
  sheet({
    version: 'v2',
    tanks: [
      sheetTank('1', { previousHeight: 122, previousVolume: 203.74, height: 171, waterInOil: 0, volume: 285.57 }),
      sheetTank('2', { previousHeight: 96.25, previousVolume: 160.74, height: 45, waterInOil: 0, volume: 75.15, sealOff: '48211', sealOn: '48367', comments: 'Hauled this morning' }),
      sheetTank('Water', { product: 2, previousHeight: 60, previousVolume: 100.2, height: 84.5, waterInOil: 0, volume: 141.12 }),
    ],
    meters: [sheetMeter('Gas sales', { reading: 184409, adjustment: 0, volume: 189 })],
    tickets: [sheetTicket()],
    production: production({ oil: 81.83, water: 40.92, gas: 189 }),
  })

describe('sheet state', () => {
  it('sends nothing when nothing changed', () => {
    expect(changes(saved(), noEdits)).toEqual({ date: '2026-12-08', version: 'v2', gauges: [], readings: [], tickets: [] })
    expect(isDirty(saved(), noEdits)).toBe(false)
    expect(changeCount(saved(), noEdits)).toBe(0)
    expect(readSheet(saved(), noEdits).problems).toEqual([])
  })

  it('shows saved values in the cells, heights as feet and inches', () => {
    const s = saved()
    expect(tankCells(s, noEdits, s.tanks[1])).toEqual({ height: '3 9', waterInOil: '', sealOff: '48211', sealOn: '48367', comments: 'Hauled this morning' })
    expect(ticketRows(s, noEdits)[0].cells).toMatchObject({ ticketNumber: 'RT-20418', opening: '8 0.25', closing: '3 9', barrels: '', bsAndW: '0.3' })
  })

  it('drops an edit when the cell is typed back to what was saved', () => {
    const s = saved()
    const base = savedTank(s.tanks[0])
    const typed = withCell({}, base, 'height', '14 4')
    expect(typed).toEqual({ height: '14 4' })
    expect(withCell(typed, base, 'height', '14 3')).toEqual({})
    expect(isDirty(s, edits({ tanks: { 'tank-1': {} } }))).toBe(false)
  })

  it('sends only the rows that changed and marks cleared rows for removal', () => {
    const s = saved()
    const result = readSheet(
      s,
      edits({
        tanks: { 'tank-1': { height: '14 4', waterInOil: '1.5' }, 'tank-water': { height: '' } },
        meters: { 'meter-gas-sales': { reading: ' ' } },
        tickets: { 'ticket-1': { barrels: '85', opening: '', closing: '' } },
        direct: { oil: '-1.83', comments: ' Correction ' },
      }),
    )

    expect(result.problems).toEqual([])
    expect(result.input).toEqual({
      date: '2026-12-08',
      version: 'v2',
      gauges: [
        { tankId: 'tank-1', height: 172, waterInOil: 1.5, sealOff: null, sealOn: null, comments: null },
        { tankId: 'tank-water', remove: true },
      ],
      readings: [{ meterId: 'meter-gas-sales', remove: true }],
      tickets: [
        {
          id: 'ticket-1', tankId: 'tank-2', ticketNumber: 'RT-20418', openingHeight: null, closingHeight: null, barrels: 85,
          dispositionId: 'disp-sale', purchaserTransporterId: 'hauler-1', bsAndW: 0.3, gravity: 38.4, temperature: 62,
          sealOff: null, sealOn: null, time: null, comments: null,
        },
      ],
      direct: { oil: -1.83, water: 0, gas: 0, comments: 'Correction' },
    })
    expect(changeCount(s, edits({ tanks: { 'tank-1': { height: '14 4' } }, direct: { oil: '1' }, removed: ['ticket-1'] }))).toBe(3)
  })

  it('sends new tickets, removals of saved ones, and nothing for a new ticket taken away again', () => {
    const s = saved()
    const added = { ...newTicket('tank-water', s), ticketNumber: ' W-7 ', barrels: '90', time: '07:40', dispositionId: 'disp-disposal' }
    const result = readSheet(s, edits({ removed: ['ticket-1'], added: [{ key: 'new-1', cells: added }] }))

    expect(result.problems).toEqual([])
    expect(result.input.tickets).toEqual([
      { id: 'ticket-1', remove: true, tankId: 'tank-2' },
      {
        tankId: 'tank-water', ticketNumber: 'W-7', openingHeight: null, closingHeight: null, barrels: 90, dispositionId: 'disp-disposal',
        purchaserTransporterId: null, bsAndW: null, gravity: null, temperature: null, sealOff: null, sealOn: null, time: '07:40:00', comments: null,
      },
    ])
    expect(ticketRows(s, edits({ removed: ['ticket-1'], added: [{ key: 'new-1', cells: added }] })).map((x) => x.key)).toEqual(['new-1'])
    expect(newTicket('tank-1', s).dispositionId).toBe('disp-sale')
    expect(isDirty(s, noEdits)).toBe(false)
  })

  it('removes the direct entry when its cells are emptied, and sends nothing when there was none', () => {
    const withDirect = sheet({ direct: { oil: 23, water: 5, gas: 310, comments: null } })
    expect(changes(withDirect, edits({ direct: { oil: '', water: '', gas: '' } })).direct).toEqual({ remove: true })
    expect(changes(sheet(), edits({ direct: { oil: ' ' } })).direct).toBeUndefined()
  })

  it('names the cells that cannot be saved and leaves their rows out', () => {
    const s = sheet()
    const bad = edits({
      tanks: {
        'tank-1': { height: '12 13' },
        'tank-2': { waterInOil: '3' },
        'tank-water': { height: '5 0', waterInOil: '2' },
      },
      meters: { 'meter-gas-sales': { reading: '-4', adjustment: 'x' } },
      added: [
        { key: 'n1', cells: { ...newTicket('tank-2', s), opening: '8 0', closing: '9 0' } },
        { key: 'n2', cells: { ...newTicket('tank-2', s), ticketNumber: 'T2', opening: '8 0', closing: '3 0', barrels: '80', bsAndW: '101' } },
        { key: 'n3', cells: { ...newTicket('tank-2', s), ticketNumber: 'T3' } },
      ],
      direct: { oil: 'abc' },
    })
    const result = readSheet(s, bad)

    expect(result.problems).toEqual([
      { row: 'tank:tank-1', field: 'height', message: 'Not a height. Try 12 6, 12-6.5 or 150.' },
      { row: 'tank:tank-2', field: 'height', message: 'Give the height, or clear the rest of the row.' },
      { row: 'tank:tank-water', field: 'waterInOil', message: 'Water in oil is recorded on oil tanks only.' },
      { row: 'meter:meter-gas-sales', field: 'reading', message: 'A reading is a number, zero or more.' },
      { row: 'meter:meter-gas-sales', field: 'adjustment', message: 'An adjustment is a number.' },
      { row: 'ticket:n1', field: 'ticketNumber', message: 'Give the ticket number.' },
      { row: 'ticket:n1', field: 'closing', message: 'The closing gauge cannot be above the opening gauge.' },
      { row: 'ticket:n2', field: 'barrels', message: 'Give opening and closing gauges, or barrels, but not both.' },
      { row: 'ticket:n2', field: 'bsAndW', message: 'BS&W is a percentage from 0 to 100.' },
      { row: 'ticket:n3', field: 'opening', message: 'Give opening and closing gauges, or barrels, but not both.' },
      { row: 'direct', field: 'oil', message: 'A number, which may be negative.' },
    ])
    expect(result.input.gauges).toEqual([{ tankId: 'tank-water', height: 60, waterInOil: 2, sealOff: null, sealOn: null, comments: null }])
    expect(result.input.readings).toEqual([])
    expect(result.input.tickets).toEqual([])
    expect(result.input.direct).toBeUndefined()

    // Water in oil above what the tank holds: 12 inches at 1.67 is 20.04 barrels.
    expect(readSheet(s, edits({ tanks: { 'tank-1': { height: '1 0', waterInOil: '20.05' } } })).problems).toEqual([
      { row: 'tank:tank-1', field: 'waterInOil', message: 'More than the tank holds at that height.' },
    ])
    expect(readSheet(s, edits({ tanks: { 'tank-1': { height: '1 0', waterInOil: '20.04' } } })).problems).toEqual([])
  })

  it('works out the day live exactly as the server does for a worked example', () => {
    // The mockup's day, typed onto the empty sheet. The server test with the same entries gives the same figures.
    const s = sheet()
    const typed = edits({
      tanks: { 'tank-1': { height: '14 3' }, 'tank-2': { height: '3 9' }, 'tank-water': { height: '84.5' } },
      meters: { 'meter-gas-sales': { reading: '184409' } },
      added: [{ key: 'n1', cells: { ...newTicket('tank-2', s), ticketNumber: 'RT-20418', opening: '8 0.25', closing: '3 9' } }],
    })

    expect(liveProduction(s, typed)).toEqual(
      production({
        oil: 81.83, oilStock: 360.72, oilPreviousStock: 364.48, oilTickets: 85.59,
        water: 40.92, waterStock: 141.12, waterPreviousStock: 100.2,
        gas: 189, gasMeters: 189,
      }),
    )

    // Once saved, with nothing typed, the cells give the same day.
    expect(liveProduction(saved(), noEdits)).toMatchObject({ oil: 81.83, water: 40.92, gas: 189 })
    expect(liveProduction(sheet(), noEdits)).toBeNull()
  })

  it('moves water in oil to water, takes deducted meters away and adds direct entry', () => {
    const s = sheet({
      meters: [
        sheetMeter('Gas sales', { previousReading: 1000 }),
        sheetMeter('Fuel bought', { counts: 2, previousReading: 500 }),
        sheetMeter('Check', { counts: 3, previousReading: 0 }),
        sheetMeter('LACT', { product: 1, previousReading: 100 }),
        sheetMeter('Power', { product: 4, previousReading: 0 }),
      ],
    })
    const live = liveProduction(
      s,
      edits({
        tanks: { 'tank-1': { height: '11 0', waterInOil: '5' } },
        meters: {
          'meter-gas-sales': { reading: '1189', adjustment: '-9' },
          'meter-fuel-bought': { reading: '520' },
          'meter-check': { reading: '700' },
          'meter-lact': { reading: '150.5' },
          'meter-power': { reading: '99' },
        },
        direct: { oil: '-0.04', gas: '1' },
      }),
    )!

    // Tank 1: 132 in is 220.44, less 5 of water, from 203.74.
    expect(live.oilStock).toBe(215.44)
    expect(live.waterStock).toBe(5)
    expect(live.oil).toBe(62.16)
    expect(live.oilMeters).toBe(50.5)
    expect(live.water).toBe(5)
    expect(live.gasMeters).toBe(160)
    expect(live.gas).toBe(161)
  })

  it('treats a first gauge as opening stock in the live figure, and a first reading as its adjustment', () => {
    const s = sheet({
      tanks: [sheetTank('1', { previousDate: null })],
      meters: [sheetMeter('Gas sales', { previousDate: null, previousReading: null })],
    })
    const live = liveProduction(s, edits({ tanks: { 'tank-1': { height: '10 0' } }, meters: { 'meter-gas-sales': { reading: '184220', adjustment: '12' } } }))!

    expect(live.oil).toBe(0)
    expect(live.oilStock).toBe(0)
    expect(live.gas).toBe(12)
  })

  it('shares the change over missed days and marks the figure estimated', () => {
    // Last gauged and read on Dec 5; today is Dec 8: a third each.
    const s = sheet({
      tanks: [sheetTank('1', { previousDate: '2026-12-05', previousHeight: 100, previousVolume: 167 })],
      meters: [sheetMeter('Gas sales', { previousDate: '2026-12-05', previousReading: 1000 })],
    })
    const live = liveProduction(s, edits({ tanks: { 'tank-1': { height: '140' } }, meters: { 'meter-gas-sales': { reading: '1301' } } }))!

    // 167.00 to 233.80: yesterday is taken as 211.53, so today is 22.27.
    expect(live.oilPreviousStock).toBe(211.53)
    expect(live.oil).toBe(22.27)
    expect(live.isOilEstimated).toBe(true)
    expect(live.gas).toBe(100.34)
    expect(live.isGasEstimated).toBe(true)
    expect(live.isWaterEstimated).toBe(false)
  })

  it('counts a ticket by barrels and one by gauges on a strapped tank', () => {
    const s = sheet({
      tanks: [
        sheetTank('1', { barrelsPerInch: 2, strapRows: [{ height: 132, barrels: 210, barrelsPerInch: 1.5 }], previousDate: null }),
        sheetTank('Water', { product: 2, previousDate: null }),
      ],
    })
    const live = liveProduction(
      s,
      edits({
        added: [
          { key: 'a', cells: { ...newTicket('tank-1', s), ticketNumber: 'A', opening: '1 8', closing: '0 10' } },
          { key: 'b', cells: { ...newTicket('tank-water', s), ticketNumber: 'B', barrels: '90' } },
          { key: 'c', cells: { ...newTicket('tank-1', s), ticketNumber: 'C' } },
        ],
      }),
    )!

    // Under the table 20 in is 42 barrels and 10 in is 27.
    expect(live.oilTickets).toBe(15)
    expect(live.waterTickets).toBe(90)
  })
})
