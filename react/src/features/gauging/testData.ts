import type { BatteryDay, BatteryEquipment, Meter, Production, Sheet, SheetMeter, SheetTank, SheetTicket, Tank } from './api'

export const gaugingGranted = {
  grantedPolicies: { 'WellStrap.Gauging': true, 'WellStrap.Gauging.Enter': true },
}

export const viewOnly = { grantedPolicies: { 'WellStrap.Gauging': true } }

export const equipmentGranted = {
  grantedPolicies: { 'WellStrap.Wells': true, 'WellStrap.Setup': true, 'WellStrap.Gauging': true, 'WellStrap.Gauging.Close': true },
}

export const tank = (name: string, overrides: Partial<Tank> = {}): Tank => ({
  id: `tank-${name.toLowerCase()}`,
  name,
  product: 1,
  nominalCapacity: 500,
  barrelsPerInch: 1.67,
  usesStrapTable: false,
  isActive: true,
  sortOrder: 10,
  comments: null,
  strapTables: [],
  ...overrides,
})

export const meter = (name: string, overrides: Partial<Meter> = {}): Meter => ({
  id: `meter-${name.toLowerCase().replace(/\s+/g, '-')}`,
  name,
  product: 3,
  counts: 1,
  meterTypeId: 'item-9-1',
  meterTypeName: 'Orifice',
  isActive: true,
  sortOrder: 10,
  comments: null,
  ...overrides,
})

/** The battery of the mockups: three active tanks, one of them on a strap table, an old tank and two meters. */
export const equipment = (overrides: Partial<BatteryEquipment> = {}): BatteryEquipment => ({
  id: 'bat-1',
  name: 'Mesa Verde Central',
  operatorId: 'op-1',
  operatorName: 'Operator 1',
  routeId: 'item-6-1',
  routeName: 'Route A',
  isActive: true,
  closedThrough: null,
  latitude: null,
  longitude: null,
  comminglePermit: '00417',
  comments: null,
  tanks: [
    tank('1', {
      usesStrapTable: true,
      strapTables: [
        { id: 'strap-1', effectiveDate: '2026-01-01', rows: [{ height: 12, barrels: 19.8, barrelsPerInch: 1.65 }] },
        {
          id: 'strap-2',
          effectiveDate: '2026-10-24',
          rows: [
            { height: 12, barrels: 19.8, barrelsPerInch: 1.65 },
            { height: 48, barrels: 79.6, barrelsPerInch: 1.66 },
          ],
        },
      ],
    }),
    tank('2', { sortOrder: 20 }),
    tank('Water', { product: 2, nominalCapacity: 300, sortOrder: 30 }),
    tank('3', { nominalCapacity: 210, barrelsPerInch: 1.17, isActive: false, sortOrder: 40 }),
  ],
  meters: [meter('Gas sales'), meter('Lease use', { counts: 3, meterTypeId: 'item-9-2', meterTypeName: 'Turbine', sortOrder: 20 })],
  ...overrides,
})

export const batteryDay = (n: number, overrides: Partial<BatteryDay> = {}): BatteryDay => ({
  id: `bat-${n}`,
  name: `Battery ${n}`,
  operatorName: 'Operator 1',
  routeId: null,
  routeName: null,
  state: 0,
  required: 4,
  entered: 0,
  ticketCount: 0,
  hasDirect: false,
  oil: null,
  water: null,
  gas: null,
  isOilEstimated: false,
  isWaterEstimated: false,
  isGasEstimated: false,
  isClosed: false,
  closedThrough: null,
  ...overrides,
})

export const sheetTank = (name: string, overrides: Partial<SheetTank> = {}): SheetTank => ({
  tankId: `tank-${name.toLowerCase()}`,
  name,
  product: 1,
  nominalCapacity: 500,
  barrelsPerInch: 1.67,
  isActive: true,
  strapRows: null,
  previousDate: '2026-12-07',
  previousHeight: null,
  previousVolume: null,
  previousWaterInOil: 0,
  height: null,
  waterInOil: null,
  sealOff: null,
  sealOn: null,
  comments: null,
  volume: null,
  isEstimated: false,
  ...overrides,
})

export const sheetMeter = (name: string, overrides: Partial<SheetMeter> = {}): SheetMeter => ({
  meterId: `meter-${name.toLowerCase().replace(/\s+/g, '-')}`,
  name,
  product: 3,
  counts: 1,
  isActive: true,
  previousDate: '2026-12-07',
  previousReading: 184220,
  reading: null,
  adjustment: null,
  comments: null,
  volume: null,
  isEstimated: false,
  ...overrides,
})

export const sheetTicket = (overrides: Partial<SheetTicket> = {}): SheetTicket => ({
  id: 'ticket-1',
  tankId: 'tank-2',
  ticketNumber: 'RT-20418',
  openingHeight: 96.25,
  closingHeight: 45,
  barrels: null,
  computedBarrels: 85.59,
  dispositionId: 'disp-sale',
  purchaserTransporterId: 'hauler-1',
  bsAndW: 0.3,
  gravity: 38.4,
  temperature: 62,
  sealOff: null,
  sealOn: null,
  time: null,
  comments: null,
  ...overrides,
})

export const production = (overrides: Partial<Production> = {}): Production => ({
  date: '2026-12-08',
  oil: 0,
  water: 0,
  gas: 0,
  oilStock: 0,
  oilPreviousStock: 0,
  oilMeters: 0,
  oilTickets: 0,
  oilDirect: 0,
  waterStock: 0,
  waterPreviousStock: 0,
  waterMeters: 0,
  waterTickets: 0,
  waterDirect: 0,
  gasMeters: 0,
  gasDirect: 0,
  isOilEstimated: false,
  isWaterEstimated: false,
  isGasEstimated: false,
  ...overrides,
})

/**
 * The entry sheet of the mockup before anything is typed for Dec 8: yesterday's gauges and reading
 * are there, today's cells are empty. Tank 1 at 10' 2" held 203.74, tank 2 at 8' 0 1/4" held 160.74,
 * the water tank at 5' 0" held 100.20, and the gas meter read 184,220.
 */
export const sheet = (overrides: Partial<Sheet> = {}): Sheet => ({
  batteryId: 'bat-1',
  batteryName: 'Mesa Verde Central',
  routeName: 'North route',
  date: '2026-12-08',
  isClosed: false,
  closedThrough: null,
  canChange: true,
  version: 'v1',
  tanks: [
    sheetTank('1', { previousHeight: 122, previousVolume: 203.74 }),
    sheetTank('2', { previousHeight: 96.25, previousVolume: 160.74 }),
    sheetTank('Water', { product: 2, nominalCapacity: 300, previousHeight: 60, previousVolume: 100.2 }),
  ],
  meters: [sheetMeter('Gas sales')],
  tickets: [],
  direct: null,
  production: null,
  previousProduction: production({ date: '2026-12-07', oil: 76.4, water: 38.1, gas: 181 }),
  dispositions: [
    { id: 'disp-sale', name: 'Sale', isActive: true },
    { id: 'disp-disposal', name: 'Disposal', isActive: true },
  ],
  purchasersTransporters: [{ id: 'hauler-1', name: 'Plains Transport', isActive: true }],
  ...overrides,
})
