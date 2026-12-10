import { http, HttpResponse } from 'msw'
import { server } from '@/test/server'
import type { EventCosts } from './api'

export const seeCosts = { 'WellStrap.JobCosts': true }
export const editCosts = { 'WellStrap.JobCosts': true, 'WellStrap.JobCosts.Edit': true }

const line = (id: string, expenseItemId: string, expenseItemName: string, expenseItemCode: string, amount: number, company?: string, comment?: string) => ({
  id, expenseItemId, expenseItemName, expenseItemCode, amount,
  serviceCompanyId: company ? `co-${company.length}` : null, serviceCompanyName: company ?? null, comment: comment ?? null,
})

/** The pump change of the stage's mockups: AFE W-2611 for 28,000.00, two days, nine lines. */
export const eventCosts = (overrides: Partial<EventCosts> = {}): EventCosts => ({
  eventId: 'ev-2',
  afeNumber: 'W-2611',
  afeAmount: 28000,
  spent: 13620,
  remaining: 14380,
  percentSpent: 48.6,
  days: [
    {
      dayId: 'day-1', workDate: '2026-06-02', hours: 9.5, total: 12395,
      lines: [
        line('c-1', 'i-1', 'Rig time', '8310', 3325, 'Llano Well Service', '9.5 h at $350'),
        line('c-2', 'i-2', 'Downhole pump', '8320', 6480, 'Permian Pump & Supply'),
        line('c-3', 'i-3', 'Rods', '8322', 1140),
        line('c-4', 'i-6', 'Trucking', '8350', 650),
        line('c-5', 'i-7', 'Supervision', '8390', 800),
      ],
    },
    {
      dayId: 'day-2', workDate: '2026-06-03', hours: 3, total: 1225,
      lines: [
        line('c-6', 'i-1', 'Rig time', '8310', 1050),
        line('c-7', 'i-5', 'Chemicals', '8340', 975),
        line('c-8', 'i-7', 'Supervision', '8390', 400),
        line('c-9', 'i-2', 'Downhole pump', '8320', -1200, 'Permian Pump & Supply', "Credit for the old pump's core"),
      ],
    },
  ],
  byExpenseItem: [
    { name: 'Downhole pump', code: '8320', amount: 5280 }, { name: 'Rig time', code: '8310', amount: 4375 }, { name: 'Supervision', code: '8390', amount: 1200 },
    { name: 'Rods', code: '8322', amount: 1140 }, { name: 'Chemicals', code: '8340', amount: 975 }, { name: 'Trucking', code: '8350', amount: 650 },
  ],
  sharedAfe: { eventCount: 2, spent: 21940, budget: 28000, ofVisibleOnly: false },
  ...overrides,
})

export const expenseItems = [
  { id: 'i-1', name: 'Rig time', code: '8310', isActive: true, sortOrder: 10 },
  { id: 'i-2', name: 'Downhole pump', code: '8320', isActive: true, sortOrder: 20 },
  { id: 'i-3', name: 'Rods', code: '8322', isActive: true, sortOrder: 30 },
  { id: 'i-9', name: 'Old item', code: null, isActive: false, sortOrder: 90 },
]
export const serviceCompanies = [
  { id: 'co-1', name: 'Llano Well Service', shortName: 'Llano', vendorNumber: null, phone: null, isActive: true },
  { id: 'co-2', name: 'Permian Pump & Supply', shortName: null, vendorNumber: null, phone: null, isActive: true },
]

export interface SentCost {
  method: string
  /** The address after /api/app/job-costs/, with its query. */
  path: string
  body: unknown
}

/** Answers an event's costs, a well's totals and the two lists, and records every change sent. */
export function answerCosts(costs: EventCosts = eventCosts(), refuse?: () => Response) {
  const sent: SentCost[] = []
  const asked: string[] = []
  const record = async ({ request }: { request: Request }) => {
    const url = new URL(request.url)
    const text = await request.text()
    sent.push({ method: request.method, path: url.pathname.replace('/api/app/job-costs/', '') + url.search, body: text ? JSON.parse(text) : undefined })
    return refuse?.() ?? HttpResponse.json(costs)
  }
  server.use(
    http.get('*/api/app/job-costs/well-1/for-well', () => {
      asked.push('for-well')
      return HttpResponse.json({ items: [{ eventId: 'ev-2', total: 13620, lineCount: 9 }, { eventId: 'ev-3', total: -150.5, lineCount: 1 }] })
    }),
    http.get('*/api/app/job-costs/:id', () => {
      asked.push('event')
      return HttpResponse.json(costs)
    }),
    http.get('*/api/app/job-cost-lists/expense-items', ({ request }) =>
      HttpResponse.json({ items: expenseItems.filter((x) => x.isActive || new URL(request.url).searchParams.get('includeInactive') === 'true') }),
    ),
    http.get('*/api/app/job-cost-lists/service-companies', () => HttpResponse.json({ items: serviceCompanies })),
    http.post('*/api/app/job-costs/*', record),
    http.put('*/api/app/job-costs/*', record),
    http.delete('*/api/app/job-costs/*', record),
  )
  return { sent, asked }
}
