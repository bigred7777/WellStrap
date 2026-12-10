import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { AppLayout } from '@/components/layout/AppLayout'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { GaugingPage } from './GaugingPage'
import { parseGaugingSearch } from './search'
import { batteryDay, viewOnly } from './testData'

const north = { routeId: 'r-north', routeName: 'North route' }
const south = { routeId: 'r-south', routeName: 'South route' }

/** The list of the mockup, in the order the server sends it: by route, then name, no route last. */
const mockupList = [
  batteryDay(1, { name: 'Mesa Verde Central', ...north, state: 2, entered: 4, oil: 81.83, water: 40.92, gas: 189, ticketCount: 1 }),
  batteryDay(2, { name: 'Cinder Draw', ...north, state: 1, required: 3, entered: 1, oil: 12.4 }),
  batteryDay(3, { name: 'Antelope Flat', ...north }),
  batteryDay(4, { name: 'Coyote Wash', ...south, state: 2, required: 0, oil: 23, water: 5, gas: 310, hasDirect: true }),
  batteryDay(5, { name: 'Juniper Tank Farm', ...south, state: 2, entered: 4, oil: -3.2, water: 18.75, gas: 0, isWaterEstimated: true }),
  batteryDay(6, { name: 'Old Camp', isClosed: true, closedThrough: '2026-11-30' }),
]

function answer(list = mockupList) {
  const asked: string[] = []
  server.use(
    http.get('*/api/app/gauging/batteries', ({ request }) => {
      asked.push(new URL(request.url).search)
      return HttpResponse.json({ items: list })
    }),
  )
  return asked
}

const rowCells = (name: RegExp) => within(screen.getByRole('row', { name })).getAllByRole('cell').map((x) => x.textContent)

describe('GaugingPage', () => {
  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['Date'] })
    vi.setSystemTime(new Date(2026, 11, 8, 9, 0, 0))
  })

  afterEach(() => {
    vi.useRealTimers()
  })

  it('lists batteries for today with their state and production', async () => {
    const asked = answer()
    renderWithProviders(<GaugingPage />, { ...viewOnly, route: '/gauging' })

    expect(await screen.findByRole('row', { name: /Mesa Verde Central/ })).toBeInTheDocument()
    expect(asked).toEqual(['?Date=2026-12-08'])
    expect(screen.getByLabelText('Date')).toHaveValue('2026-12-08')
    expect(screen.getByText(/Batteries for today: Tuesday, December 8, 2026\./)).toBeInTheDocument()
    expect(rowCells(/Mesa Verde Central/)).toEqual(['Mesa Verde Central', 'Done', '81.83', '40.92', '189', '1 run ticket'])
    expect(rowCells(/Cinder Draw/)).toEqual(['Cinder Draw', 'Started', '12.40', '—', '—', '1 of 3 entered'])
    expect(rowCells(/Antelope Flat/)).toEqual(['Antelope Flat', 'Not started', '—', '—', '—', ''])
    expect(rowCells(/Coyote Wash/)).toEqual(['Coyote Wash', 'Done', '23.00', '5.00', '310', 'Direct entry'])

    // A negative figure is not hidden, and an estimate says so.
    expect(rowCells(/Juniper Tank Farm/)).toEqual(['Juniper Tank Farm', 'Done', '-3.20', '18.75est.', '0', 'Negative oil: check the gauges'])
    expect(screen.getByText('3 of 6 done · 1 started · 2 not started')).toBeInTheDocument()
  })

  it('offers the three views of gauging, with Batteries current whatever the day', async () => {
    answer()
    renderWithProviders(<GaugingPage />, { ...viewOnly, route: '/gauging?date=2026-12-01' })

    const links = within(await screen.findByRole('navigation', { name: 'Gauging views' })).getAllByRole('link')
    expect(links.map((x) => [x.textContent, x.getAttribute('href')])).toEqual([
      ['Batteries', '/gauging'], ['Well tests', '/gauging/tests'], ['Injection', '/gauging/injection'],
    ])
    expect(links.filter((x) => x.getAttribute('aria-current') === 'page').map((x) => x.textContent)).toEqual(['Batteries'])
  })

  it('groups by route when batteries have routes', async () => {
    answer()
    renderWithProviders(<GaugingPage />, { ...viewOnly, route: '/gauging' })

    await screen.findByRole('row', { name: /Mesa Verde Central/ })
    const rows = screen.getAllByRole('row').slice(1).map((x) => x.textContent ?? '')
    expect(rows.map((x) => x.replace(/(Done|Started|Not started).*$/, ''))).toEqual([
      'North route', 'Mesa Verde Central', 'Cinder Draw', 'Antelope Flat', 'South route', 'Coyote Wash', 'Juniper Tank Farm', 'No route', 'Old Camp',
    ])
  })

  it('leaves out the route headings and the route filter when no battery has a route', async () => {
    answer([batteryDay(1), batteryDay(2)])
    renderWithProviders(<GaugingPage />, { ...viewOnly, route: '/gauging' })

    await screen.findByRole('row', { name: /Battery 1/ })
    expect(screen.getAllByRole('row')).toHaveLength(3)
    expect(screen.queryByLabelText('Route')).not.toBeInTheDocument()
  })

  it('moves a day back and forward, never past today, and keeps the date in the address', async () => {
    const asked = answer()
    const { router } = renderWithProviders(<GaugingPage />, { ...viewOnly, route: '/gauging' })
    await screen.findByRole('row', { name: /Mesa Verde Central/ })

    expect(screen.getByRole('button', { name: 'Next day' })).toBeDisabled()
    expect(screen.queryByRole('button', { name: 'Today' })).not.toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Previous day' }))
    await waitFor(() => expect(router.state.location.search).toEqual({ date: '2026-12-07' }))
    expect(screen.getByLabelText('Date')).toHaveValue('2026-12-07')
    expect(screen.getByText(/Batteries for one day: Monday, December 7, 2026\./)).toBeInTheDocument()
    await waitFor(() => expect(asked).toContain('?Date=2026-12-07'))

    // The arrow keys do the same, and the right arrow stops at today.
    fireEvent.keyDown(window, { key: 'ArrowLeft' })
    await waitFor(() => expect(router.state.location.search).toEqual({ date: '2026-12-06' }))
    fireEvent.keyDown(window, { key: 'ArrowRight' })
    await waitFor(() => expect(router.state.location.search).toEqual({ date: '2026-12-07' }))
    await userEvent.click(screen.getByRole('button', { name: 'Next day' }))
    await waitFor(() => expect(router.state.location.search).toEqual({}))
    fireEvent.keyDown(window, { key: 'ArrowRight' })
    expect(router.state.location.search).toEqual({})

    // Typing in the filter does not turn the page.
    fireEvent.keyDown(screen.getByLabelText('Find a battery'), { key: 'ArrowLeft' })
    expect(router.state.location.search).toEqual({})

    // A date typed into the box, and back with Today.
    fireEvent.change(screen.getByLabelText('Date'), { target: { value: '2026-11-30' } })
    await waitFor(() => expect(router.state.location.search).toEqual({ date: '2026-11-30' }))
    await userEvent.click(screen.getByRole('button', { name: 'Today' }))
    await waitFor(() => expect(router.state.location.search).toEqual({}))
  })

  it('opens on the date in the address, and on today when that date is in the future or not a date', async () => {
    expect(parseGaugingSearch({ date: '2026-12-07', route: 'r-north', filter: ' camp ' })).toEqual({ date: '2026-12-07', route: 'r-north', filter: ' camp ' })
    expect(parseGaugingSearch({ date: '2026-12-08' })).toEqual({})
    expect(parseGaugingSearch({ date: '2026-12-09' })).toEqual({})
    expect(parseGaugingSearch({ date: '2026-02-30', route: '', filter: 5, other: 'x' })).toEqual({ filter: '5' })
    expect(parseGaugingSearch({ date: 'yesterday' })).toEqual({})

    const asked = answer()
    renderWithProviders(<GaugingPage />, { ...viewOnly, route: '/gauging?date=2026-12-01' })
    await screen.findByRole('row', { name: /Mesa Verde Central/ })
    expect(asked).toEqual(['?Date=2026-12-01'])
  })

  it('filters by route and by text', async () => {
    answer()
    const { router } = renderWithProviders(<GaugingPage />, { ...viewOnly, route: '/gauging' })
    await screen.findByRole('row', { name: /Mesa Verde Central/ })

    expect(within(screen.getByLabelText('Route')).getAllByRole('option').map((x) => x.textContent)).toEqual([
      'All routes', 'North route', 'South route', 'No route',
    ])
    await userEvent.selectOptions(screen.getByLabelText('Route'), 'South route')
    await waitFor(() => expect(screen.queryByRole('row', { name: /Mesa Verde Central/ })).not.toBeInTheDocument())
    expect(screen.getByRole('row', { name: /Coyote Wash/ })).toBeInTheDocument()
    expect(screen.getByText('2 of 2 done · 0 started · 0 not started')).toBeInTheDocument()
    expect(router.state.location.search).toEqual({ route: 'r-south' })

    await userEvent.type(screen.getByLabelText('Find a battery'), 'JUNI')
    await waitFor(() => expect(screen.queryByRole('row', { name: /Coyote Wash/ })).not.toBeInTheDocument())
    expect(screen.getByRole('row', { name: /Juniper Tank Farm/ })).toBeInTheDocument()

    await userEvent.type(screen.getByLabelText('Find a battery'), 'x')
    expect(await screen.findByText('No battery matches.')).toBeInTheDocument()

    await userEvent.clear(screen.getByLabelText('Find a battery'))
    await userEvent.selectOptions(screen.getByLabelText('Route'), 'No route')
    await waitFor(() => expect(screen.getByRole('row', { name: /Old Camp/ })).toBeInTheDocument())
    expect(screen.queryByRole('row', { name: /Coyote Wash/ })).not.toBeInTheDocument()
  })

  it('marks closed batteries', async () => {
    answer()
    renderWithProviders(<GaugingPage />, { ...viewOnly, route: '/gauging' })

    const row = await screen.findByRole('row', { name: /Old Camp/ })
    expect(within(row).getByText('Closed through Nov 30')).toBeInTheDocument()
    expect(within(screen.getByRole('row', { name: /Mesa Verde Central/ })).queryByText(/Closed through/)).not.toBeInTheDocument()
  })

  it('links each battery to its sheet for the date shown', async () => {
    answer()
    renderWithProviders(<GaugingPage />, { ...viewOnly, route: '/gauging?date=2026-12-05' })

    expect(await screen.findByRole('link', { name: 'Mesa Verde Central' })).toHaveAttribute('href', '/gauging/bat-1/2026-12-05')
    expect(screen.getByRole('link', { name: 'Old Camp' })).toHaveAttribute('href', '/gauging/bat-6/2026-12-05')
  })

  it('says so when there are no batteries, with a link to Setup for those who may', async () => {
    answer([])
    const first = renderWithProviders(<GaugingPage />, { ...viewOnly, route: '/gauging' })
    expect(await screen.findByText(/There are no active batteries\./)).toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Add batteries in Setup' })).not.toBeInTheDocument()
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
    first.unmount()

    answer([])
    renderWithProviders(<GaugingPage />, { grantedPolicies: { 'WellStrap.Gauging': true, 'WellStrap.Setup': true }, route: '/gauging' })
    expect(await screen.findByRole('link', { name: 'Add batteries in Setup' })).toHaveAttribute('href', '/setup/batteries')
  })

  it('shows what went wrong when the list cannot be read', async () => {
    server.use(http.get('*/api/app/gauging/batteries', () => HttpResponse.json({ error: { message: 'The list is not available.' } }, { status: 500 })))
    renderWithProviders(<GaugingPage />, { ...viewOnly, route: '/gauging' })
    expect(await screen.findByRole('alert')).toHaveTextContent('The list is not available.')
  })

  it('shows the Gauging menu item only with the permission', async () => {
    const without = renderWithProviders(<AppLayout />, { grantedPolicies: { 'WellStrap.Wells': true } })
    await screen.findByRole('link', { name: 'Wells' })
    expect(screen.queryByRole('link', { name: 'Gauging' })).not.toBeInTheDocument()
    without.unmount()

    renderWithProviders(<AppLayout />, { grantedPolicies: { 'WellStrap.Wells': true, 'WellStrap.Gauging': true } })
    expect(await screen.findByRole('link', { name: 'Gauging' })).toHaveAttribute('href', '/gauging')
    expect(screen.getAllByRole('link').map((x) => x.textContent)).toEqual(['WellStrap', 'Wells', 'Gauging', 'Events'])
  })
})
