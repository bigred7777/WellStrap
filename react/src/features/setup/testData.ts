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
  ...overrides,
})

export const statuses = [
  { id: 'st-a', code: 'A', name: 'Active', isActive: true, sortOrder: 10, isProducing: true, includeInAllocation: true, injectionReportingRequired: false },
  { id: 'st-si', code: 'SI', name: 'Shut-in', isActive: true, sortOrder: 20, isProducing: false, includeInAllocation: false, injectionReportingRequired: false },
  { id: 'st-old', code: 'OLD', name: 'Retired status', isActive: false, sortOrder: 30, isProducing: false, includeInAllocation: false, injectionReportingRequired: false },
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
}

/** Answers every list request, so a form that offers the lists can render. */
export function answerLists() {
  server.use(
    http.get('*/api/app/lists/statuses', () => HttpResponse.json({ items: statuses })),
    http.get('*/api/app/lists/classes', () => HttpResponse.json({ items: classes })),
    http.get('*/api/app/lists/lift-types', () => HttpResponse.json({ items: liftTypes })),
    http.get('*/api/app/lists/items', ({ request }) => {
      const kind = Number(new URL(request.url).searchParams.get('kind'))
      return HttpResponse.json({ items: itemsByKind[kind] ?? [] })
    }),
  )
}

export function refusal(code: string, message: string) {
  return HttpResponse.json({ error: { code, message } }, { status: 403 })
}
