import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { delay, http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { answerFormData, canEdit, row, viewOnly } from './testData'
import { WellsPage } from './WellsPage'

/** Answers the list and records each request's query string. */
function listReturns(items: object[] | ((params: URLSearchParams) => object[]), totalCount?: number, wait = 0) {
  answerFormData()
  const requests: URLSearchParams[] = []
  server.use(
    http.get('*/api/app/wells', async ({ request }) => {
      const params = new URL(request.url).searchParams
      requests.push(params)
      const result = typeof items === 'function' ? items(params) : items
      if (wait && requests.length > 1) {
        await delay(wait)
      }

      return HttpResponse.json({ totalCount: totalCount ?? result.length, items: result })
    }),
  )
  return requests
}

describe('WellsPage', () => {
  it('tells a limited user what their access is limited to', async () => {
    listReturns([row(1)])
    server.use(
      http.get('*/api/app/user-access/mine', () => HttpResponse.json({ isLimited: true, assigned: [{ kind: 3, name: 'North Loop' }] })),
    )
    renderWithProviders(<WellsPage />, viewOnly)
    expect(await screen.findByRole('note')).toHaveTextContent('Your access is limited to: North Loop (route).')
  })

  it('shows no note to someone who sees everything', async () => {
    listReturns([row(1)])
    renderWithProviders(<WellsPage />, viewOnly)
    await screen.findAllByRole('row')
    expect(screen.queryByRole('note')).not.toBeInTheDocument()
  })

  it('shows lease and well number, operator, API, county, status, lift, battery, route and foreman', async () => {
    listReturns([row(7)])
    renderWithProviders(<WellsPage />, viewOnly)

    const line = await screen.findByRole('row', { name: /Arroyo State # 7/ })
    expect(within(line).getByRole('link', { name: 'Arroyo State # 7' })).toHaveAttribute('href', '/wells/well-7')
    for (const text of ['Juniper Basin Oil', 'Eddy, NM', 'Active', 'Oil', 'Rod pump', 'Arroyo Central', 'Route A', 'Dana Ortiz']) {
      expect(within(line).getByText(text)).toBeInTheDocument()
    }
  })

  it('formats a 10-digit API number as 42-501-12345', async () => {
    listReturns([row(1, { apiNumber: '4250112345' }), row(2, { apiNumber: '425011234501' }), row(3, { apiNumber: null })])
    renderWithProviders(<WellsPage />, viewOnly)

    expect(await screen.findByText('42-501-12345')).toBeInTheDocument()
    expect(screen.getByText('42-501-12345-01')).toBeInTheDocument()
  })

  it('shows "+1" beside the status of a well with two completions', async () => {
    listReturns([row(1, { completionCount: 2 }), row(2)])
    renderWithProviders(<WellsPage />, viewOnly)

    expect(within(await screen.findByRole('row', { name: /# 1/ })).getByText('+1')).toBeInTheDocument()
    expect(within(screen.getByRole('row', { name: /# 2/ })).queryByText(/^\+/)).not.toBeInTheDocument()
  })

  it('waits 300 ms after typing before it asks the server', async () => {
    const requests = listReturns([row(1)])
    renderWithProviders(<WellsPage />, viewOnly)
    await screen.findByRole('row', { name: /# 1/ })

    await userEvent.type(screen.getByLabelText('Search wells'), 'arroyo')

    await waitFor(() => expect(requests.at(-1)?.get('filter')).toBe('arroyo'))
    // One request for the finished word; none for "a", "ar", "arr" on the way.
    expect(requests.map((x) => x.get('filter'))).toEqual([null, 'arroyo'])
  })

  it('sends each chosen filter and returns to page 1', async () => {
    const requests = listReturns(Array.from({ length: 25 }, (_, i) => row(i + 1)), 60)
    renderWithProviders(<WellsPage />, viewOnly)
    await screen.findByRole('row', { name: /# 1$|# 1 / })

    await userEvent.click(screen.getByRole('button', { name: 'Next' }))
    await waitFor(() => expect(requests.at(-1)?.get('skipCount')).toBe('25'))

    await screen.findByRole('option', { name: 'Shut-in' })
    await userEvent.selectOptions(screen.getByLabelText('Status'), 'Shut-in')
    await waitFor(() => expect(requests.at(-1)?.get('statusId')).toBe('st-si'))
    expect(requests.at(-1)?.get('skipCount')).toBe('0')

    await userEvent.selectOptions(screen.getByLabelText('Route'), 'Route B')
    await userEvent.selectOptions(screen.getByLabelText('Foreman'), 'Lee Tran')
    await userEvent.selectOptions(screen.getByLabelText('Class'), 'Oil')
    await userEvent.selectOptions(screen.getByLabelText('Lift type'), 'ESP')
    await userEvent.selectOptions(screen.getByLabelText('Operator'), 'Juniper Basin Oil')
    await userEvent.type(screen.getByLabelText('State'), 'nm')

    await waitFor(() => expect(requests.at(-1)?.get('state')).toBe('NM'))
    const last = requests.at(-1)!
    expect(Object.fromEntries(last)).toMatchObject({
      statusId: 'st-si', routeId: 'item-6-2', foremanId: 'item-4-2', classId: 'cl-oil', liftTypeId: 'lt-esp', operatorId: 'op-1', state: 'NM',
    })
  })

  it('asks for the next page and keeps the old rows visible while it loads', async () => {
    const requests = listReturns(
      (params) => (params.get('skipCount') === '25' ? [row(26)] : Array.from({ length: 25 }, (_, i) => row(i + 1))),
      26,
      150,
    )
    renderWithProviders(<WellsPage />, viewOnly)
    expect(await screen.findByText('Showing 1 to 25 of 26')).toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: 'Next' }))

    // The first page is still on screen while the second is on its way.
    expect(screen.getByRole('link', { name: 'Arroyo State # 3' })).toBeInTheDocument()
    expect(await screen.findByRole('link', { name: 'Arroyo State # 26' })).toBeInTheDocument()
    expect(screen.getByText('Showing 26 to 26 of 26')).toBeInTheDocument()
    expect(requests.at(-1)?.get('maxResultCount')).toBe('25')
  })

  it('sorts by a column when its heading is clicked, and reverses on the second click', async () => {
    const requests = listReturns([row(1)])
    renderWithProviders(<WellsPage />, viewOnly)
    await screen.findByRole('row', { name: /# 1/ })

    await userEvent.click(screen.getByRole('button', { name: /Status/ }))
    await waitFor(() => expect(requests.at(-1)?.get('sorting')).toBe('statusName'))
    expect(screen.getByRole('columnheader', { name: /Status/ })).toHaveAttribute('aria-sort', 'ascending')

    await userEvent.click(screen.getByRole('button', { name: /Status/ }))
    await waitFor(() => expect(requests.at(-1)?.get('sorting')).toBe('statusName desc'))
    expect(screen.getByRole('columnheader', { name: /Status/ })).toHaveAttribute('aria-sort', 'descending')
  })

  it('restores filters, sort and page from the address', async () => {
    const requests = listReturns([row(51)], 80)
    renderWithProviders(<WellsPage />, {
      ...viewOnly,
      route: '/wells?filter=bluff&statusId=st-si&sort=apiNumber%20desc&page=2&nonsense=1',
    })

    await screen.findByRole('row', { name: /# 51/ })
    expect(Object.fromEntries(requests[0])).toEqual({
      filter: 'bluff', statusId: 'st-si', sorting: 'apiNumber desc', skipCount: '50', maxResultCount: '25',
    })
    expect(screen.getByLabelText('Search wells')).toHaveValue('bluff')
    await screen.findByRole('option', { name: 'Shut-in' })
    expect(screen.getByLabelText('Status')).toHaveValue('st-si')
    expect(screen.getByText('Showing 51 to 51 of 80')).toBeInTheDocument()
  })

  it('says "No wells match" with a clear-filters button when the result is empty', async () => {
    const requests = listReturns((params) => (params.get('filter') ? [] : [row(1)]))
    renderWithProviders(<WellsPage />, { ...viewOnly, route: '/wells?filter=zzz' })

    expect(await screen.findByText('No wells match.')).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Clear filters' }))

    expect(await screen.findByRole('row', { name: /# 1/ })).toBeInTheDocument()
    expect(screen.getByLabelText('Search wells')).toHaveValue('')
    expect(requests.at(-1)?.get('filter')).toBeNull()
  })

  it('says "No wells yet" without a clear button when nothing is filtered', async () => {
    listReturns([])
    renderWithProviders(<WellsPage />, viewOnly)

    expect(await screen.findByText('No wells yet.')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Clear filters' })).not.toBeInTheDocument()
  })

  it('offers "Add well" only with the WellStrap.Wells.Edit permission', async () => {
    listReturns([row(1)])
    const first = renderWithProviders(<WellsPage />, viewOnly)
    await screen.findByRole('row', { name: /# 1/ })
    expect(screen.queryByRole('link', { name: 'Add well' })).not.toBeInTheDocument()
    first.unmount()

    listReturns([row(1)])
    renderWithProviders(<WellsPage />, canEdit)
    expect(await screen.findByRole('link', { name: 'Add well' })).toHaveAttribute('href', '/wells/new')
  })
})
