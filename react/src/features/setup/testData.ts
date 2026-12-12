import { http, HttpResponse } from 'msw'
import { server } from '@/test/server'

export const setupGranted = { grantedPolicies: { 'WellStrap.Wells': true, 'WellStrap.Setup': true } }

export const operator = (n: number, overrides: object = {}) => ({
  id: `op-${n}`,
  name: `Operator ${n}`,
  leaseIdLabel: null,
  wellIdLabel: null,
  auxId1Label: null,
  auxId2Label: null,
  isActive: true,
  ...overrides,
})

export const lease = (n: number, overrides: object = {}) => ({
  id: `lease-${n}`,
  operatorId: 'op-1',
  operatorName: 'Operator 1',
  name: `Lease ${n}`,
  officialName: null,
  regulatoryId: null,
  companyLeaseId: null,
  comments: null,
  wellCount: 0,
  ...overrides,
})

export const battery = (n: number, overrides: object = {}) => ({
  id: `bat-${n}`,
  operatorId: 'op-1',
  operatorName: 'Operator 1',
  name: `Battery ${n}`,
  isActive: true,
  routeId: null,
  routeName: null,
  closedThrough: null,
  latitude: null,
  longitude: null,
  comments: null,
  ...overrides,
})

export const statuses = [
  { id: 'st-a', code: 'A', name: 'Active', isActive: true, sortOrder: 10, isProducing: true, includeInAllocation: true, injectionReportingRequired: false, statusOnlyMaySet: true },
  { id: 'st-si', code: 'SI', name: 'Shut-in', isActive: true, sortOrder: 20, isProducing: false, includeInAllocation: false, injectionReportingRequired: false, statusOnlyMaySet: false },
  { id: 'st-old', code: 'OLD', name: 'Retired status', isActive: false, sortOrder: 30, isProducing: false, includeInAllocation: false, injectionReportingRequired: false, statusOnlyMaySet: true },
]

export const classes = [
  { id: 'cl-oil', code: 'OIL', name: 'Oil', isActive: true, sortOrder: 10, isProducing: true, isInjection: false },
  { id: 'cl-wiw', code: 'WIW', name: 'Water injection', isActive: true, sortOrder: 20, isProducing: false, isInjection: true },
]

export const liftTypes = [
  { id: 'lt-rod', code: 'ROD', name: 'Rod pump', isActive: true, sortOrder: 10 },
  { id: 'lt-esp', code: 'ESP', name: 'ESP', isActive: true, sortOrder: 20 },
]

export const listItem = (kind: number, n: number, name: string, isActive = true) => ({
  id: `item-${kind}-${n}`,
  kind,
  name,
  isActive,
  sortOrder: n * 10,
})

/** Name-only list entries by kind number, as the fake server answers them. */
export const itemsByKind: Record<number, object[]> = {
  1: [listItem(1, 1, 'Juniper Draw')],
  2: [listItem(2, 1, 'Permian Office')],
  3: [listItem(3, 1, 'Sam Reyes')],
  4: [listItem(4, 1, 'Dana Ortiz'), listItem(4, 2, 'Lee Tran'), listItem(4, 3, 'Gone Foreman', false)],
  5: [listItem(5, 1, 'Ada Park')],
  6: [listItem(6, 1, 'Route A'), listItem(6, 2, 'Route B')],
  7: [listItem(7, 1, 'Core')],
  8: [listItem(8, 1, 'San Andres'), listItem(8, 2, 'Wolfcamp')],
  9: [listItem(9, 1, 'Orifice'), listItem(9, 2, 'Turbine')],
  10: [listItem(10, 1, 'Plains Transport')],
  11: [listItem(11, 1, 'Sale'), listItem(11, 2, 'Disposal')],
}

export const stringTypes = [
  { id: 'sty-surf', code: 'SURF', name: 'Surface casing', kind: 1, isActive: true, sortOrder: 20 },
  { id: 'sty-prod', code: 'PROD', name: 'Production casing', kind: 1, isActive: true, sortOrder: 40 },
  { id: 'sty-liner', code: 'LINER', name: 'Production liner', kind: 2, isActive: true, sortOrder: 50 },
  { id: 'sty-tbg', code: 'TBG', name: 'Tubing', kind: 3, isActive: true, sortOrder: 60 },
  { id: 'sty-rods', code: 'RODS', name: 'Rods', kind: 4, isActive: true, sortOrder: 70 },
]

export const componentTypes = [
  { id: 'ct-casing', name: 'Casing', kind: 1, isMainPipe: true, symbol: 1, isActive: true, sortOrder: 10 },
  { id: 'ct-shoe', name: 'Float shoe', kind: 1, isMainPipe: false, symbol: 3, isActive: true, sortOrder: 30 },
  { id: 'ct-tubing', name: 'Tubing', kind: 3, isMainPipe: true, symbol: 1, isActive: true, sortOrder: 10 },
  { id: 'ct-packer', name: 'Packer', kind: 3, isMainPipe: false, symbol: 5, isActive: true, sortOrder: 40 },
  { id: 'ct-rods', name: 'Rods', kind: 4, isMainPipe: true, symbol: 1, isActive: true, sortOrder: 10 },
  { id: 'ct-pump', name: 'Insert pump', kind: 4, isMainPipe: false, symbol: 8, isActive: true, sortOrder: 60 },
]

export const plugTypes = [
  { id: 'pt-cement', name: 'Cement plug', symbol: 1, isActive: true, sortOrder: 10 },
  { id: 'pt-cibp', name: 'Cast iron bridge plug', symbol: 2, isActive: true, sortOrder: 20 },
]

export const cementTopMethods = [
  { id: 'ctm-circ', name: 'Circulated', isActive: true, sortOrder: 10 },
  { id: 'ctm-cbl', name: 'Cement bond log', isActive: true, sortOrder: 30 },
]

/** Answers every list request, so a form that offers the lists can render. */
export function answerLists() {
  server.use(
    http.get('*/api/app/lists/statuses', () => HttpResponse.json({ items: statuses })),
    http.get('*/api/app/lists/classes', () => HttpResponse.json({ items: classes })),
    http.get('*/api/app/lists/lift-types', () => HttpResponse.json({ items: liftTypes })),
    http.get('*/api/app/lists/string-types', () => HttpResponse.json({ items: stringTypes })),
    http.get('*/api/app/lists/component-types', ({ request }) => {
      const kind = new URL(request.url).searchParams.get('kind')
      return HttpResponse.json({ items: componentTypes.filter((x) => !kind || String(x.kind) === kind) })
    }),
    http.get('*/api/app/lists/plug-types', () => HttpResponse.json({ items: plugTypes })),
    http.get('*/api/app/lists/cement-top-methods', () => HttpResponse.json({ items: cementTopMethods })),
    http.get('*/api/app/lists/items', ({ request }) => {
      const kind = Number(new URL(request.url).searchParams.get('kind'))
      return HttpResponse.json({ items: itemsByKind[kind] ?? [] })
    }),
  )
}

export function refusal(code: string, message: string) {
  return HttpResponse.json({ error: { code, message } }, { status: 403 })
}

export const zoneChoices = {
  usual: [
    { name: 'America/New_York', display: 'Eastern (New York)' },
    { name: 'America/Chicago', display: 'Central (Chicago)' },
    { name: 'America/Denver', display: 'Mountain (Denver)' },
    { name: 'America/Phoenix', display: 'Mountain, no daylight saving (Phoenix)' },
    { name: 'America/Los_Angeles', display: 'Pacific (Los Angeles)' },
    { name: 'America/Anchorage', display: 'Alaska (Anchorage)' },
    { name: 'Pacific/Honolulu', display: 'Hawaii (Honolulu)' },
  ],
  all: ['America/Chicago', 'America/Denver', 'America/Edmonton', 'America/Halifax', 'America/New_York', 'Pacific/Auckland', 'UTC'],
  server: 'America/Chicago',
}

export const timeZone = (overrides: object = {}) => ({
  zone: 'America/Chicago',
  display: 'Central (Chicago)',
  isSet: true,
  now: '2026-12-11T21:12:00',
  today: '2026-12-11',
  shortName: 'CST',
  ...overrides,
})
