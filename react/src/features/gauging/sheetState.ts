import { meterCounts, meterProducts, tankProducts, type Production, type SaveSheetInput, type SaveTicket, type Sheet, type SheetMeter, type SheetTank } from './api'
import { heightText, parseHeight } from './heights'
import { cents, daysBetween, shareCents, tankCents, yesterdayCents } from './math'

/*
 * What is typed on a sheet. The sheet from the server is never changed; the user's typing is kept
 * beside it as edits, cell by cell, and a cell typed back to what was saved stops being an edit.
 * So after the sheet is read again, cells the user did not touch show what the server now has.
 */

export interface TankCells {
  height: string
  waterInOil: string
  sealOff: string
  sealOn: string
  comments: string
}

export interface MeterCells {
  reading: string
  adjustment: string
  comments: string
}

export interface TicketCells {
  tankId: string
  ticketNumber: string
  opening: string
  closing: string
  barrels: string
  dispositionId: string
  purchaserTransporterId: string
  bsAndW: string
  gravity: string
  temperature: string
  sealOff: string
  sealOn: string
  time: string
  comments: string
}

export interface DirectCells {
  oil: string
  water: string
  gas: string
  comments: string
}

export interface SheetEdits {
  tanks: Record<string, Partial<TankCells>>
  meters: Record<string, Partial<MeterCells>>
  /** Changes to saved tickets, by ticket id. */
  tickets: Record<string, Partial<TicketCells>>
  /** Saved tickets to take away. */
  removed: string[]
  /** Tickets added and not yet saved, each with a key of its own. */
  added: { key: string; cells: TicketCells }[]
  direct: Partial<DirectCells>
}

export const noEdits: SheetEdits = { tanks: {}, meters: {}, tickets: {}, removed: [], added: [], direct: {} }

const text = (value: number | string | null | undefined) => (value === null || value === undefined ? '' : String(value))
/** A number that is zero when nothing was entered reads better as an empty cell. */
const textUnlessZero = (value: number | null | undefined) => (value ? String(value) : '')

export function savedTank(tank: SheetTank): TankCells {
  return {
    height: heightText(tank.height),
    waterInOil: textUnlessZero(tank.waterInOil),
    sealOff: tank.sealOff ?? '',
    sealOn: tank.sealOn ?? '',
    comments: tank.comments ?? '',
  }
}

export function savedMeter(meter: SheetMeter): MeterCells {
  return { reading: text(meter.reading), adjustment: textUnlessZero(meter.adjustment), comments: meter.comments ?? '' }
}

export function savedTicket(ticket: Sheet['tickets'][number]): TicketCells {
  return {
    tankId: ticket.tankId,
    ticketNumber: ticket.ticketNumber,
    opening: heightText(ticket.openingHeight),
    closing: heightText(ticket.closingHeight),
    barrels: text(ticket.barrels),
    dispositionId: ticket.dispositionId ?? '',
    purchaserTransporterId: ticket.purchaserTransporterId ?? '',
    bsAndW: text(ticket.bsAndW),
    gravity: text(ticket.gravity),
    temperature: text(ticket.temperature),
    sealOff: ticket.sealOff ?? '',
    sealOn: ticket.sealOn ?? '',
    time: ticket.time?.slice(0, 5) ?? '',
    comments: ticket.comments ?? '',
  }
}

export function savedDirect(sheet: Sheet): DirectCells {
  const direct = sheet.direct
  return direct
    ? { oil: text(direct.oil), water: text(direct.water), gas: text(direct.gas), comments: direct.comments ?? '' }
    : { oil: '', water: '', gas: '', comments: '' }
}

/** A new, empty ticket on the given tank. */
export function newTicket(tankId: string, sheet: Sheet): TicketCells {
  return {
    tankId,
    ticketNumber: '',
    opening: '',
    closing: '',
    barrels: '',
    dispositionId: sheet.dispositions.find((x) => x.isActive)?.id ?? '',
    purchaserTransporterId: '',
    bsAndW: '',
    gravity: '',
    temperature: '',
    sealOff: '',
    sealOn: '',
    time: '',
    comments: '',
  }
}

/** Puts a typed value into a set of edits, or takes the edit out when it is what was saved. */
export function withCell<T extends object>(edits: Partial<T>, saved: T, name: keyof T, value: string): Partial<T> {
  const next = { ...edits }
  if ((saved[name] as unknown as string) === value) {
    delete next[name]
  } else {
    next[name] = value as never
  }

  return next
}

export const tankCells = (_sheet: Sheet, edits: SheetEdits, tank: SheetTank): TankCells => ({ ...savedTank(tank), ...edits.tanks[tank.tankId] })
export const meterCells = (_sheet: Sheet, edits: SheetEdits, meter: SheetMeter): MeterCells => ({ ...savedMeter(meter), ...edits.meters[meter.meterId] })
export const directCells = (sheet: Sheet, edits: SheetEdits): DirectCells => ({ ...savedDirect(sheet), ...edits.direct })

/** A ticket as the sheet shows it: saved or new, with what has been typed over it. */
export interface TicketRow {
  key: string
  id?: string
  cells: TicketCells
  isChanged: boolean
}

/** Every ticket on the sheet that has not been taken away: the saved ones, then the new. */
export function ticketRows(sheet: Sheet, edits: SheetEdits): TicketRow[] {
  const saved = sheet.tickets
    .filter((x) => !edits.removed.includes(x.id))
    .map((x) => ({
      key: x.id,
      id: x.id,
      cells: { ...savedTicket(x), ...edits.tickets[x.id] },
      isChanged: Object.keys(edits.tickets[x.id] ?? {}).length > 0,
    }))
  return [...saved, ...edits.added.map((x) => ({ key: x.key, cells: x.cells, isChanged: true }))]
}

/** A cell that cannot be saved as typed, and why. */
export interface Problem {
  /** `tank:<id>`, `meter:<id>`, `ticket:<key>` or `direct`. */
  row: string
  field: string
  message: string
}

const badHeight = 'Not a height. Try 12 6, 12-6.5 or 150.'

function amount(value: string): number | null {
  const typed = value.trim().replace(/,/g, '')
  if (typed === '') {
    return 0
  }

  return /^-?(\d+(\.\d*)?|\.\d+)$/.test(typed) ? Number(typed) : null
}

const blankToNull = (value: string) => value.trim() || null

/** The barrels a tank holds at a typed height, in cents, or null when the height cannot be read. */
export function typedTankCents(tank: SheetTank, height: string): number | null {
  const inches = parseHeight(height)
  return inches === null ? null : tankCents(inches, tank.barrelsPerInch, tank.strapRows)
}

/**
 * The volume a meter shows for the day, in cents, from a typed reading: the reading less the one
 * before it, plus the adjustment, and over a gap only today's equal share. A first reading gives
 * its adjustment. Null when the cells cannot be read.
 */
export function typedMeterCents(meter: SheetMeter, cells: MeterCells, date: string): number | null {
  const reading = amount(cells.reading)
  const adjustment = amount(cells.adjustment)
  if (cells.reading.trim() === '' || reading === null || adjustment === null) {
    return null
  }

  if (meter.previousReading === null || meter.previousDate === null) {
    return cents(adjustment)
  }

  return shareCents(cents(reading) - cents(meter.previousReading) + cents(adjustment), daysBetween(meter.previousDate, date))
}

/** The gross barrels of a ticket as typed, in cents, or null when it cannot be worked out yet. */
export function typedTicketCents(sheet: Sheet, cells: TicketCells): number | null {
  if (cells.barrels.trim() !== '') {
    const barrels = amount(cells.barrels)
    return barrels === null ? null : cents(barrels)
  }

  const tank = sheet.tanks.find((x) => x.tankId === cells.tankId)
  const opening = tank ? typedTankCents(tank, cells.opening) : null
  const closing = tank ? typedTankCents(tank, cells.closing) : null
  return opening === null || closing === null ? null : opening - closing
}

/**
 * What a save would send, and the cells that stand in its way. Only rows that differ from what is
 * saved are sent; a row whose reading was cleared is sent for removal.
 */
export function readSheet(sheet: Sheet, edits: SheetEdits): { input: SaveSheetInput; problems: Problem[] } {
  const input: SaveSheetInput = { date: sheet.date, version: sheet.version, gauges: [], readings: [], tickets: [] }
  const problems: Problem[] = []

  for (const tank of sheet.tanks) {
    if (Object.keys(edits.tanks[tank.tankId] ?? {}).length === 0) {
      continue
    }

    const row = `tank:${tank.tankId}`
    const cells = tankCells(sheet, edits, tank)
    if (cells.height.trim() === '') {
      if (tank.height !== null) {
        input.gauges.push({ tankId: tank.tankId, remove: true })
      } else if (Object.values(cells).some((x) => x.trim() !== '')) {
        problems.push({ row, field: 'height', message: 'Give the height, or clear the rest of the row.' })
      }

      continue
    }

    const height = parseHeight(cells.height)
    const waterInOil = amount(cells.waterInOil)
    if (height === null) {
      problems.push({ row, field: 'height', message: badHeight })
    }

    if (waterInOil === null || waterInOil < 0) {
      problems.push({ row, field: 'waterInOil', message: 'Barrels of water, zero or more.' })
    } else if (waterInOil > 0 && tank.product !== tankProducts.oil) {
      problems.push({ row, field: 'waterInOil', message: 'Water in oil is recorded on oil tanks only.' })
    } else if (height !== null && cents(waterInOil) > tankCents(height, tank.barrelsPerInch, tank.strapRows)) {
      problems.push({ row, field: 'waterInOil', message: 'More than the tank holds at that height.' })
    }

    if (height !== null && waterInOil !== null) {
      input.gauges.push({
        tankId: tank.tankId,
        height,
        waterInOil,
        sealOff: blankToNull(cells.sealOff),
        sealOn: blankToNull(cells.sealOn),
        comments: blankToNull(cells.comments),
      })
    }
  }

  for (const meter of sheet.meters) {
    if (Object.keys(edits.meters[meter.meterId] ?? {}).length === 0) {
      continue
    }

    const row = `meter:${meter.meterId}`
    const cells = meterCells(sheet, edits, meter)
    if (cells.reading.trim() === '') {
      if (meter.reading !== null) {
        input.readings.push({ meterId: meter.meterId, remove: true })
      } else if (Object.values(cells).some((x) => x.trim() !== '')) {
        problems.push({ row, field: 'reading', message: 'Give the reading, or clear the rest of the row.' })
      }

      continue
    }

    const reading = amount(cells.reading)
    const adjustment = amount(cells.adjustment)
    if (reading === null || reading < 0) {
      problems.push({ row, field: 'reading', message: 'A reading is a number, zero or more.' })
    }

    if (adjustment === null) {
      problems.push({ row, field: 'adjustment', message: 'An adjustment is a number.' })
    }

    if (reading !== null && reading >= 0 && adjustment !== null) {
      input.readings.push({ meterId: meter.meterId, reading, adjustment, comments: blankToNull(cells.comments) })
    }
  }

  for (const id of edits.removed) {
    const ticket = sheet.tickets.find((x) => x.id === id)
    if (ticket) {
      input.tickets.push({ id, remove: true, tankId: ticket.tankId })
    }
  }

  for (const ticket of ticketRows(sheet, edits).filter((x) => x.isChanged)) {
    const row = `ticket:${ticket.key}`
    const cells = ticket.cells
    const found: Problem[] = []
    if (cells.ticketNumber.trim() === '') {
      found.push({ row, field: 'ticketNumber', message: 'Give the ticket number.' })
    }

    const hasOpening = cells.opening.trim() !== ''
    const hasClosing = cells.closing.trim() !== ''
    const hasBarrels = cells.barrels.trim() !== ''
    const opening = hasOpening ? parseHeight(cells.opening) : null
    const closing = hasClosing ? parseHeight(cells.closing) : null
    const barrels = hasBarrels ? amount(cells.barrels) : null
    if (hasOpening && opening === null) {
      found.push({ row, field: 'opening', message: badHeight })
    }

    if (hasClosing && closing === null) {
      found.push({ row, field: 'closing', message: badHeight })
    }

    if (hasBarrels && (barrels === null || barrels < 0)) {
      found.push({ row, field: 'barrels', message: 'Barrels, zero or more.' })
    }

    if ((hasOpening || hasClosing) === hasBarrels || hasOpening !== hasClosing) {
      found.push({ row, field: hasBarrels ? 'barrels' : 'opening', message: 'Give opening and closing gauges, or barrels, but not both.' })
    } else if (opening !== null && closing !== null && closing > opening) {
      found.push({ row, field: 'closing', message: 'The closing gauge cannot be above the opening gauge.' })
    }

    const optional = (field: keyof TicketCells, label: string): number | null => {
      if (cells[field].trim() === '') {
        return null
      }

      const value = amount(cells[field])
      if (value === null) {
        found.push({ row, field, message: `${label} is a number.` })
      }

      return value
    }

    const bsAndW = optional('bsAndW', 'BS&W')
    if (bsAndW !== null && (bsAndW < 0 || bsAndW > 100)) {
      found.push({ row, field: 'bsAndW', message: 'BS&W is a percentage from 0 to 100.' })
    }

    const gravity = optional('gravity', 'Gravity')
    const temperature = optional('temperature', 'Temperature')
    problems.push(...found)
    if (found.length === 0) {
      const saved: SaveTicket = {
        tankId: cells.tankId,
        ticketNumber: cells.ticketNumber.trim(),
        openingHeight: opening,
        closingHeight: closing,
        barrels,
        dispositionId: cells.dispositionId || null,
        purchaserTransporterId: cells.purchaserTransporterId || null,
        bsAndW,
        gravity,
        temperature,
        sealOff: blankToNull(cells.sealOff),
        sealOn: blankToNull(cells.sealOn),
        time: cells.time ? `${cells.time}:00` : null,
        comments: blankToNull(cells.comments),
      }
      input.tickets.push(ticket.id ? { id: ticket.id, ...saved } : saved)
    }
  }

  if (Object.keys(edits.direct).length > 0) {
    const cells = directCells(sheet, edits)
    if (Object.values(cells).every((x) => x.trim() === '')) {
      if (sheet.direct) {
        input.direct = { remove: true }
      }
    } else {
      const [oil, water, gas] = [amount(cells.oil), amount(cells.water), amount(cells.gas)]
      for (const [field, value] of [['oil', oil], ['water', water], ['gas', gas]] as const) {
        if (value === null) {
          problems.push({ row: 'direct', field, message: 'A number, which may be negative.' })
        }
      }

      if (oil !== null && water !== null && gas !== null) {
        input.direct = { oil, water, gas, comments: blankToNull(cells.comments) }
      }
    }
  }

  return { input, problems }
}

/** What a save would send. */
export function changes(sheet: Sheet, edits: SheetEdits): SaveSheetInput {
  return readSheet(sheet, edits).input
}

/** How many rows differ from what is saved. */
export function changeCount(sheet: Sheet, edits: SheetEdits): number {
  return (
    sheet.tanks.filter((x) => Object.keys(edits.tanks[x.tankId] ?? {}).length > 0).length +
    sheet.meters.filter((x) => Object.keys(edits.meters[x.meterId] ?? {}).length > 0).length +
    Object.values(edits.tickets).filter((x) => Object.keys(x).length > 0).length +
    edits.removed.length +
    edits.added.length +
    (Object.keys(edits.direct).length > 0 ? 1 : 0)
  )
}

export function isDirty(sheet: Sheet, edits: SheetEdits): boolean {
  return changeCount(sheet, edits) > 0
}

/**
 * The day's oil, water and gas from what is on the sheet now, typed or saved, worked out as the
 * server does. Null when nothing is entered. A tank or meter with nothing in its cell adds nothing,
 * so on a day that lies between two gauges the saved figure, which holds the estimates, is the one
 * to show until something is typed.
 */
export function liveProduction(sheet: Sheet, edits: SheetEdits): Production | null {
  let entered = false
  const c = {
    oilStock: 0, oilPreviousStock: 0, oilMeters: 0, oilTickets: 0, oilDirect: 0,
    waterStock: 0, waterPreviousStock: 0, waterMeters: 0, waterTickets: 0, waterDirect: 0,
    gasMeters: 0, gasDirect: 0,
  }
  const estimated = { oil: false, water: false, gas: false }

  for (const tank of sheet.tanks) {
    const cells = tankCells(sheet, edits, tank)
    const volume = typedTankCents(tank, cells.height)
    if (volume === null) {
      continue
    }

    entered = true
    if (tank.previousDate === null || tank.previousVolume === null || tank.product === tankProducts.other) {
      // A tank's first gauge is opening stock, not production.
      continue
    }

    const gap = daysBetween(tank.previousDate, sheet.date)
    const water = cents(amount(cells.waterInOil) ?? 0)
    const before = yesterdayCents(cents(tank.previousVolume), volume, gap)
    const waterBefore = yesterdayCents(cents(tank.previousWaterInOil ?? 0), water, gap)
    if (tank.product === tankProducts.oil) {
      c.oilStock += volume - water
      c.oilPreviousStock += before - waterBefore
      c.waterStock += water
      c.waterPreviousStock += waterBefore
      estimated.oil ||= gap > 1
      estimated.water ||= gap > 1 && (water !== 0 || waterBefore !== 0)
    } else {
      c.waterStock += volume
      c.waterPreviousStock += before
      estimated.water ||= gap > 1
    }
  }

  for (const meter of sheet.meters) {
    const cells = meterCells(sheet, edits, meter)
    const volume = typedMeterCents(meter, cells, sheet.date)
    if (volume === null) {
      continue
    }

    entered = true
    if (meter.counts === meterCounts.notCounted) {
      continue
    }

    const signed = meter.counts === meterCounts.deducted ? -volume : volume
    const gap = meter.previousDate ? daysBetween(meter.previousDate, sheet.date) : 1
    if (meter.product === meterProducts.oil) {
      c.oilMeters += signed
      estimated.oil ||= gap > 1
    } else if (meter.product === meterProducts.water) {
      c.waterMeters += signed
      estimated.water ||= gap > 1
    } else if (meter.product === meterProducts.gas) {
      c.gasMeters += signed
      estimated.gas ||= gap > 1
    }
  }

  for (const ticket of ticketRows(sheet, edits)) {
    entered = true
    const barrels = typedTicketCents(sheet, ticket.cells)
    const product = sheet.tanks.find((x) => x.tankId === ticket.cells.tankId)?.product
    if (barrels === null) {
      continue
    }

    if (product === tankProducts.oil) {
      c.oilTickets += barrels
    } else if (product === tankProducts.water) {
      c.waterTickets += barrels
    }
  }

  const direct = directCells(sheet, edits)
  if (Object.values(direct).some((x) => x.trim() !== '')) {
    entered = true
    c.oilDirect = cents(amount(direct.oil) ?? 0)
    c.waterDirect = cents(amount(direct.water) ?? 0)
    c.gasDirect = cents(amount(direct.gas) ?? 0)
  }

  if (!entered) {
    return null
  }

  const b = Object.fromEntries(Object.entries(c).map(([key, value]) => [key, value / 100])) as typeof c
  return {
    date: sheet.date,
    ...b,
    oil: (c.oilMeters + c.oilStock - c.oilPreviousStock + c.oilTickets + c.oilDirect) / 100,
    water: (c.waterMeters + c.waterStock - c.waterPreviousStock + c.waterTickets + c.waterDirect) / 100,
    gas: (c.gasMeters + c.gasDirect) / 100,
    isOilEstimated: estimated.oil,
    isWaterEstimated: estimated.water,
    isGasEstimated: estimated.gas,
  }
}
