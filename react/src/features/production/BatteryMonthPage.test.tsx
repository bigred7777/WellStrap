import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import type { BatteryMonth } from './api'
import { BatteryMonthPage } from './BatteryMonthPage'
import { batteryDay, batteryMonth, monthWell, productionAndMore, productionOnly } from './testData'

const at = (month = '2026-12') => ({ route: `/production/bat-1/${month}` })
const cells = (row: HTMLElement) => within(row).getAllByRole('cell').map((x) => x.textContent)
const rowsOf = (name: string) => within(screen.getByRole('region', { name })).getAllByRole('row')

function answer(data: BatteryMonth = batteryMonth(), after: BatteryMonth = data) {
  const state = { asked: [] as string[], recalculations: [] as unknown[] }
  server.use(
    http.get('*/api/app/production/bat-1/battery-month', ({ request }) => {
      const month = new URL(request.url).searchParams.get('Month')!
      state.asked.push(month)
      return HttpResponse.json({ ...data, month })
    }),
    http.post('*/api/app/production/bat-1/recalculate', async ({ request }) => {
      state.recalculations.push(await request.json())
      return HttpResponse.json(after)
    }),
  )
  return state
}

describe('BatteryMonthPage', () => {
  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['Date'] })
    vi.setSystemTime(new Date('2026-12-08T15:00:00Z'))
  })
  afterEach(() => vi.useRealTimers())

  it('shows the days with what the battery made, the sum of tests beside the oil, and how each was allocated', async () => {
    answer()
    renderWithProviders(<BatteryMonthPage />, { ...productionAndMore, ...at() })

    expect(await screen.findByRole('heading', { name: 'Mesa Verde Central' })).toBeInTheDocument()
    expect(screen.getByText('December 2026 · North route · closed through Nov 30, 2026')).toBeInTheDocument()
    const rows = rowsOf('Days')
    expect(within(rows[0]).getAllByRole('columnheader').map((x) => x.textContent)).toEqual([
      'Day', 'Oil (bbl)', 'Sum of tests', 'Difference', 'Water (bbl)', 'Gas (MCF)', 'Allocation',
    ])
    expect(cells(rows[1])).toEqual(['Dec 1', '25.70', '25.70', '0.0%', '36.00', '142', 'allocated'])
    // The battery made less than its wells' tests add up to.
    expect(cells(rows[2])).toEqual(['Dec 2', '24.10', '25.70', '-6.2%', '36.00', '142', 'allocated'])
    expect(cells(rows[3])).toEqual(['Dec 3', '25.70', '—', '—', '36.00', '142', 'not allocatedA well has no test'])
    // Gas was nothing that day: allocated, with no tests to set beside it.
    expect(cells(rows[4])).toEqual(['Dec 4', '7.30', '7.30', '0.0%', '36.00', '0', 'allocated'])
    expect(cells(rows[5])).toEqual(['Month so far', '82.80', '', '', '144.00', '426', '3 of 4 days allocated'])
    expect(screen.getByRole('alert')).toHaveTextContent('1 day was not allocated.')
  })

  it('has the month as a graph above the days', async () => {
    answer()
    renderWithProviders(<BatteryMonthPage />, at())

    const days = await screen.findByRole('region', { name: 'Days' })
    const graph = screen.getByRole('region', { name: 'The month as a graph' })
    expect(within(graph).getByRole('img', { name: /^December 2026, Dec 1, 2026 to Dec 31, 2026/ })).toBeInTheDocument()
    // December 3 was not allocated.
    expect(graph.querySelectorAll('[data-shaded]')).toHaveLength(1)
    expect(graph.compareDocumentPosition(days) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
  })

  it('links a reason to where it is fixed, for those who may go there', async () => {
    answer(batteryMonth({
      batteryDays: [
        batteryDay('2026-12-03', { oilStatus: 3, waterStatus: 1, gasStatus: 3, lackingTest: 2 }),
        batteryDay('2026-12-04', { oilStatus: 4, waterStatus: 4, gasStatus: 4 }),
      ],
    }))
    const view = renderWithProviders(<BatteryMonthPage />, { ...productionAndMore, ...at() })

    // Only some products: the reason says which.
    expect(await screen.findByRole('link', { name: '2 wells have no test (oil, gas)' })).toHaveAttribute('href', '/gauging/tests/bat-1/2026-12-03')
    expect(screen.getByText('No well was producing')).toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'No well was producing' })).not.toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Dec 3' })).toHaveAttribute('href', '/gauging/bat-1/2026-12-03')
    expect(screen.getByRole('alert')).toHaveTextContent('2 days were not allocated.')
    view.unmount()

    // Without Gauging there is nowhere to send them.
    answer()
    renderWithProviders(<BatteryMonthPage />, { ...productionOnly, ...at() })
    expect(await screen.findByText('A well has no test')).toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'A well has no test' })).not.toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Dec 3' })).not.toBeInTheDocument()
  })

  it('shows what each well was allocated, a product at a time, with totals over allocated days only', async () => {
    answer()
    renderWithProviders(<BatteryMonthPage />, { ...productionAndMore, ...at() })
    await screen.findByRole('heading', { name: 'Mesa Verde Central' })

    let rows = rowsOf('By well')
    expect(within(rows[0]).getAllByRole('columnheader').map((x) => x.textContent)).toEqual([
      'Day', 'Mesa Verde Unit # 1', 'Mesa Verde Unit # 2', 'Mesa Verde Unit # 3', 'Battery',
    ])
    expect(cells(rows[1])).toEqual(['Dec 1', '4.20', '3.10', '18.40', '25.70'])
    expect(cells(rows[2])).toEqual(['Dec 2', '3.94', '2.91', '17.25', '24.10'])
    // Not allocated: a dash for each well that was there. Well 3 had left.
    expect(cells(rows[3])).toEqual(['Dec 3', '—', '—', 'not here', '25.70'])
    expect(within(rows[3]).getAllByText('—')[0]).toHaveClass('text-amber-700')
    expect(cells(rows[4])).toEqual(['Dec 4', '4.20', '3.10', 'not here', '7.30'])
    expect(cells(rows[5])).toEqual(['Allocated days', '12.34', '9.11', '35.65', '57.10'])

    await userEvent.click(screen.getByRole('button', { name: 'Water' }))
    rows = rowsOf('By well')
    expect(cells(rows[1])).toEqual(['Dec 1', '24.00', '0.00', '12.00', '36.00'])
    expect(cells(rows[5])).toEqual(['Allocated days', '84.00', '0.00', '24.00', '108.00'])
    expect(screen.getByRole('button', { name: 'Water' })).toHaveAttribute('aria-pressed', 'true')

    await userEvent.click(screen.getByRole('button', { name: 'Gas' }))
    expect(cells(rowsOf('By well')[1])).toEqual(['Dec 1', '18', '0', '124', '142'])
  })

  it('marks the days a well was down for part of, beside what it was allocated', async () => {
    const data = batteryMonth()
    data.wells[1].days[1] = { ...data.wells[1].days[1], hoursDown: 5.5 }
    data.wells[0].days[3] = { ...data.wells[0].days[3], hoursDown: 24 }
    answer(data)
    renderWithProviders(<BatteryMonthPage />, { ...productionAndMore, ...at() })
    await screen.findByRole('heading', { name: 'Mesa Verde Central' })

    const rows = rowsOf('By well')
    expect(within(within(rows[2]).getAllByRole('cell')[2]).getByText('5.5 h down')).toBeInTheDocument()
    expect(within(within(rows[4]).getAllByRole('cell')[1]).getByText('down all day')).toBeInTheDocument()
    // Nobody else is marked.
    expect(within(rows[1]).queryByText(/down/)).not.toBeInTheDocument()
  })

  it('lists the tests the wells are running on, pointing out an old one', async () => {
    answer(batteryMonth({
      wells: [
        ...batteryMonth().wells,
        monthWell(4, { statusName: 'Shut-in', isProducing: false, oilShare: 0, days: [{ date: '2026-12-04', completionId: 'comp-4', oil: 0, water: 0, gas: 0, hoursDown: 0 }] }),
        monthWell(5, { testDate: null, testOilRate: null, testWaterRate: null, testGasRate: null, oilShare: null, wellId: null, name: '(deleted well)' }),
      ],
    }))
    renderWithProviders(<BatteryMonthPage />, { ...productionAndMore, ...at() })
    await screen.findByRole('heading', { name: 'Mesa Verde Central' })

    const rows = rowsOf('Tests the wells are running on')
    expect(within(rows[0]).getAllByRole('columnheader').map((x) => x.textContent)).toEqual(['Well', 'Status', 'Test used', 'Oil', 'Water', 'Gas', 'Share of oil'])
    expect(cells(rows[1])).toEqual(['Mesa Verde Unit # 1', 'Active', 'Nov 30, 2026 · 8 days old', '4.20', '12.00', '9', '16.3%'])
    expect(cells(rows[2])).toEqual(['Mesa Verde Unit # 2', 'Active', 'Sep 14, 2026 · 85 days old', '3.10', '0.00', '0', '42.5%'])
    expect(within(rows[2]).getByText('85 days old')).toHaveClass('text-amber-700')
    expect(within(rows[1]).getByText('8 days old')).not.toHaveClass('text-amber-700')
    expect(cells(rows[4])).toEqual(['Mesa Verde Unit # 4', 'Shut-in', 'Nov 30, 2026 · 8 days old', '4.20', '12.00', '9', 'not producing'])
    expect(cells(rows[5])).toEqual(['(deleted well)', 'Active', 'never tested', '—', '—', '—', '—'])
    expect(await within(rows[1]).findByRole('link', { name: 'Mesa Verde Unit # 1' })).toHaveAttribute('href', '/wells/well-1/production')
    expect(within(rows[5]).queryByRole('link')).not.toBeInTheDocument()
  })

  it('moves a month at a time for the same battery and never past this month', async () => {
    const state = answer()
    const { router } = renderWithProviders(<BatteryMonthPage />, { ...productionAndMore, ...at() })
    await screen.findByRole('heading', { name: 'Mesa Verde Central' })

    expect(screen.getByRole('button', { name: 'Next month' })).toBeDisabled()
    expect(screen.getByRole('link', { name: '← Production' })).toHaveAttribute('href', '/production')
    await userEvent.click(screen.getByRole('button', { name: 'Previous month, November' }))
    await waitFor(() => expect(router.state.location.pathname).toBe('/production/bat-1/2026-11'))
    await waitFor(() => expect(state.asked).toEqual(['2026-12', '2026-11']))
  })

  it('does not open a month that has not come or something that is not a month', async () => {
    answer()
    const view = renderWithProviders(<BatteryMonthPage />, { ...productionAndMore, ...at('2027-03') })
    expect(await screen.findByText(/That month has not come yet\./)).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Open this month' })).toHaveAttribute('href', '/production/bat-1/2026-12')
    view.unmount()

    renderWithProviders(<BatteryMonthPage />, { ...productionAndMore, ...at('soon') })
    expect(await screen.findByText(/That is not a month\./)).toBeInTheDocument()
  })

  it('says when the battery has no figures in the month', async () => {
    answer(batteryMonth({ batteryDays: [], wells: [] }))
    renderWithProviders(<BatteryMonthPage />, { ...productionAndMore, ...at() })
    expect(await screen.findByText('This battery has no production figures in December 2026.')).toBeInTheDocument()
    expect(screen.queryByRole('region', { name: 'By well' })).not.toBeInTheDocument()
  })

  it('recalculates the open days at once', async () => {
    const after = batteryMonth({ batteryDays: batteryMonth().batteryDays.map((x) => (x.date === '2026-12-03' ? batteryDay('2026-12-03') : x)) })
    const state = answer(batteryMonth({ closedThrough: null }), after)
    renderWithProviders(<BatteryMonthPage />, { ...productionAndMore, ...at() })
    await screen.findByRole('heading', { name: 'Mesa Verde Central' })

    await userEvent.click(screen.getByRole('button', { name: 'Recalculate' }))
    // Nothing closed in the month: there is nothing to ask.
    await waitFor(() => expect(state.recalculations).toEqual([{ month: '2026-12', includeClosed: false }]))
    expect(await screen.findByText('Recalculated.')).toBeInTheDocument()
    expect(cells(rowsOf('Days')[3])).toEqual(['Dec 3', '25.70', '25.70', '0.0%', '36.00', '142', 'allocated'])
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    expect(state.asked).toEqual(['2026-12'])
  })

  it('asks about closed days before recalculating a month that has some', async () => {
    const state = answer(batteryMonth({ closedThrough: '2026-12-02' }))
    renderWithProviders(<BatteryMonthPage />, { ...productionAndMore, ...at() })
    await screen.findByRole('heading', { name: 'Mesa Verde Central' })

    await userEvent.click(screen.getByRole('button', { name: 'Recalculate' }))
    const dialog = await screen.findByRole('dialog', { name: 'Recalculate December 2026?' })
    expect(dialog).toHaveTextContent('Mesa Verde Central is closed through Dec 2, 2026.')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Open days only' }))
    await waitFor(() => expect(state.recalculations).toEqual([{ month: '2026-12', includeClosed: false }]))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())

    await userEvent.click(screen.getByRole('button', { name: 'Recalculate' }))
    await userEvent.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Closed days too' }))
    await waitFor(() => expect(state.recalculations.at(-1)).toEqual({ month: '2026-12', includeClosed: true }))

    await userEvent.click(screen.getByRole('button', { name: 'Recalculate' }))
    await userEvent.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Cancel' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(state.recalculations).toHaveLength(2)
  })

  it('offers Recalculate only to those the server says may', async () => {
    answer(batteryMonth({ canRecalculate: false }))
    renderWithProviders(<BatteryMonthPage />, { ...productionOnly, ...at() })
    await screen.findByRole('heading', { name: 'Mesa Verde Central' })
    expect(screen.queryByRole('button', { name: 'Recalculate' })).not.toBeInTheDocument()
  })
})
