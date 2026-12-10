import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { answerLists } from '@/features/setup/testData'
import { viewOnly } from '@/features/wells/testData'
import { eventRow } from '@/features/wells/events/testData'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { EventsPage } from './EventsPage'

const down = [
  eventRow({ id: 'ev-9', wellId: 'well-9', wellName: 'Red Bluff # 3', summary: 'Hole in casing, evaluating', reasonName: 'Hole in casing', statusName: 'Waiting on orders', downFrom: '2026-11-12T08:00:00', hoursDown: 664, routeName: 'South Loop' }),
  eventRow({ hoursDown: 33.5 }),
  eventRow({ id: 'ev-7', wellId: 'well-7', wellName: 'Dry Fork # 4', summary: 'Electrical', category: 2, reasonName: 'Electrical', statusName: null, downFrom: '2026-12-09T21:40:00', hoursDown: 2.2, routeName: null }),
]

function answer(items = down, totalCount = items.length) {
  const asked: string[] = []
  answerLists()
  server.use(
    http.get('*/api/app/leases', () => HttpResponse.json({ items: [{ id: 'lease-1', name: 'Arroyo State', operatorId: 'op-1', operatorName: 'Juniper Basin Oil', isActive: true }] })),
    http.get('*/api/app/well-events', ({ request }) => {
      asked.push(new URL(request.url).search)
      return HttpResponse.json({ items, totalCount, downNowCount: 3, openCount: 5 })
    }),
  )
  return asked
}

const show = (search = '') => renderWithProviders(<EventsPage />, { ...viewOnly, route: `/events${search}` })
const cells = (row: HTMLElement) => within(row).getAllByRole('cell').map((x) => x.textContent)

describe('EventsPage', () => {
  it('opens on the wells that are down now, with how long each has been down', async () => {
    const asked = answer()
    show()

    const rows = await screen.findAllByRole('row')
    expect(within(rows[0]).getAllByRole('columnheader').map((x) => x.textContent)).toEqual([
      'Well', 'Summary', 'Category', 'Reason', 'Status', 'Down from', 'Down for', 'Route',
    ])
    expect(cells(rows[1])).toEqual(['Red Bluff # 3', 'Hole in casing, evaluating', 'Subsurface', 'Hole in casing', 'Waiting on orders', 'Nov 12, 2026, 8:00 AM', '27 d 16 h', 'South Loop'])
    expect(cells(rows[3])).toEqual(['Dry Fork # 4', 'Electrical', 'Surface', 'Electrical', '', 'Dec 9, 2026, 9:40 PM', '2 h', ''])
    expect(within(rows[1]).getByRole('link', { name: 'Red Bluff # 3' })).toHaveAttribute('href', '/wells/well-9/events')
    expect(within(rows[1]).getByRole('link', { name: 'Hole in casing, evaluating' })).toHaveAttribute('href', '/wells/well-9/events/ev-9')

    expect(asked[0]).toBe('?view=0&skipCount=0&maxResultCount=50')
    expect(screen.getByRole('button', { name: 'Down now · 3' })).toHaveAttribute('aria-pressed', 'true')
    expect(screen.getByRole('button', { name: 'Open · 5' })).toHaveAttribute('aria-pressed', 'false')
    // Dates belong to the list of every event.
    expect(screen.queryByLabelText('From')).not.toBeInTheDocument()
  })

  it('says so when no well is down', async () => {
    answer([])
    show()
    expect(await screen.findByText('No wells are down.')).toBeInTheDocument()
  })

  it('lists every event between two dates, with the day it is filed under and when it came back', async () => {
    const asked = answer([eventRow({ id: 'ev-3', summary: 'Breaker tripped in storm', date: '2026-09-19', downFrom: '2026-09-19T06:10:00', backOn: '2026-09-19T11:40:00', isDown: false, hoursDown: 5.5 })])
    const view = show()
    await screen.findAllByRole('row')

    await userEvent.click(screen.getByRole('button', { name: 'All' }))
    await waitFor(() => expect(view.router.state.location.search).toMatchObject({ view: 2 }))
    await waitFor(() => expect(asked.at(-1)).toBe('?view=2&skipCount=0&maxResultCount=50'))
    const rows = await screen.findAllByRole('row')
    expect(within(rows[0]).getAllByRole('columnheader').map((x) => x.textContent)).toEqual([
      'Date', 'Well', 'Summary', 'Category', 'Reason', 'Status', 'Down from', 'Back on', 'Hours down', 'Route',
    ])
    expect(cells(rows[1])).toEqual(['Sep 19, 2026', 'Arroyo State # 14H', 'Breaker tripped in storm', 'Subsurface', 'Rod part', 'Waiting on rig', 'Sep 19, 2026, 6:10 AM', 'Sep 19, 2026, 11:40 AM', '5.5', 'Route A'])

    await userEvent.type(screen.getByLabelText('From'), '2026-09-01')
    await waitFor(() => expect(asked.at(-1)).toBe('?view=2&skipCount=0&maxResultCount=50&from=2026-09-01'))
    await userEvent.selectOptions(screen.getByLabelText('Category'), 'Surface')
    await userEvent.selectOptions(screen.getByLabelText('Route'), 'Route B')
    await userEvent.selectOptions(screen.getByLabelText('Lease'), 'Arroyo State')
    await waitFor(() => expect(view.router.state.location.search).toEqual({ view: 2, category: 2, routeId: 'item-6-2', leaseId: 'lease-1', from: '2026-09-01' }))
    await waitFor(() => expect(asked.at(-1)).toBe('?view=2&skipCount=0&maxResultCount=50&category=2&leaseId=lease-1&routeId=item-6-2&from=2026-09-01'))
  })

  it('opens where its address says, and pages through a long list', async () => {
    const asked = answer(down, 120)
    const view = show('?view=1&page=1')

    await screen.findAllByRole('row')
    expect(asked[0]).toBe('?view=1&skipCount=50&maxResultCount=50')
    expect(screen.getByRole('button', { name: 'Open · 5' })).toHaveAttribute('aria-pressed', 'true')
    // The fixture answers three rows whatever the page.
    expect(screen.getByText('51 to 53 of 120')).toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: 'Next' }))
    await waitFor(() => expect(asked.at(-1)).toBe('?view=1&skipCount=100&maxResultCount=50'))
    await userEvent.click(screen.getByRole('button', { name: 'Previous' }))
    await waitFor(() => expect(view.router.state.location.search).toEqual({ view: 1, page: 1 }))

    // Changing what is listed starts again from the first page.
    await userEvent.click(screen.getByRole('button', { name: 'Down now · 3' }))
    await waitFor(() => expect(view.router.state.location.search).toEqual({}))
  })
})
