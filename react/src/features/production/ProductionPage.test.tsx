import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { ProductionPage } from './ProductionPage'
import { answerProductionMonth, batterySummary, productionMonth, productionOnly } from './testData'

const at = (search = '') => ({ ...productionOnly, route: `/production${search}` })
const cells = (row: HTMLElement) => within(row).getAllByRole('cell').map((x) => x.textContent)

describe('ProductionPage', () => {
  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['Date'] })
    vi.setSystemTime(new Date('2026-12-08T15:00:00Z'))
  })
  afterEach(() => vi.useRealTimers())

  it('lists batteries by route with the month’s totals and how its days were allocated', async () => {
    const asked = answerProductionMonth()
    renderWithProviders(<ProductionPage />, at())

    const rows = await screen.findAllByRole('row')
    expect(asked).toEqual(['2026-12'])
    expect(screen.getByText('December 2026 so far: 8 days')).toBeInTheDocument()
    expect(within(rows[0]).getAllByRole('columnheader').map((x) => x.textContent)).toEqual([
      'Battery', 'Wells', 'Oil (bbl)', 'Water (bbl)', 'Gas (MCF)', 'Days gauged', 'Allocation',
    ])
    expect(rows[1]).toHaveTextContent('North route')
    expect(cells(rows[2])).toEqual(['Mesa Verde Central', '7', '333.42', '1,033.60', '728', '8 of 8', '2 days not allocated'])
    expect(cells(rows[3])).toEqual(['Cottonwood North', '6', '401.15', '2,210.60', '640', '8 of 8', 'all days allocated'])
    expect(rows[4]).toHaveTextContent('South route')
    expect(rows[6]).toHaveTextContent('No route')
    // A battery nobody gauged has dashes, not zeros, and says so.
    expect(cells(rows[7])).toEqual(['Dry Fork Battery', '0', '—', '—', '—', '0 of 8', 'not gauged'])
    expect(cells(rows[8])).toEqual(['All batteries', '', '1,189.62', '4,747.00', '4,488', '', ''])
    // A battery opens its month.
    expect(screen.getByRole('link', { name: 'Mesa Verde Central' })).toHaveAttribute('href', '/production/bat-mesa-verde-central/2026-12')
  })

  it('counts one day as one day, and a battery gauged on only some days', async () => {
    answerProductionMonth(productionMonth({ batteries: [batterySummary('Mesa Verde Central', { daysGauged: 5, daysNotAllocated: 1 })] }))
    renderWithProviders(<ProductionPage />, at())
    const rows = await screen.findAllByRole('row')
    expect(cells(rows[2]).slice(5)).toEqual(['5 of 8', '1 day not allocated'])
  })

  it('moves a month at a time, keeps the month in the address, and never goes past this month', async () => {
    const asked = answerProductionMonth()
    const { router } = renderWithProviders(<ProductionPage />, at())
    await screen.findAllByRole('row')

    expect(screen.getByRole('button', { name: 'Next month' })).toBeDisabled()
    await userEvent.click(screen.getByRole('button', { name: 'Previous month, November' }))
    await waitFor(() => expect(router.state.location.search).toEqual({ month: '2026-11' }))
    await waitFor(() => expect(asked.at(-1)).toBe('2026-11'))
    // A past month is whole.
    expect(await screen.findByText('November 2026: 8 days')).toBeInTheDocument()
    expect(await screen.findByRole('link', { name: 'Mesa Verde Central' })).toHaveAttribute('href', '/production/bat-mesa-verde-central/2026-11')

    await userEvent.click(screen.getByRole('button', { name: 'Next month' }))
    // This month is the address without a month.
    await waitFor(() => expect(router.state.location.search).toEqual({}))
  })

  it('takes its month from the address and opens this month for one that has not come', async () => {
    const asked = answerProductionMonth()
    const view = renderWithProviders(<ProductionPage />, at('?month=2026-03'))
    await screen.findAllByRole('row')
    expect(asked).toEqual(['2026-03'])
    expect(screen.getByLabelText('Month')).toHaveValue('2026-03')
    view.unmount()

    renderWithProviders(<ProductionPage />, at('?month=2027-06'))
    await waitFor(() => expect(asked.at(-1)).toBe('2026-12'))
  })

  it('filters by route', async () => {
    answerProductionMonth()
    const { router } = renderWithProviders(<ProductionPage />, at())
    await screen.findAllByRole('row')

    expect(within(screen.getByLabelText('Route')).getAllByRole('option').map((x) => x.textContent)).toEqual(['All routes', 'North route', 'South route', 'No route'])
    await userEvent.selectOptions(screen.getByLabelText('Route'), 'South route')
    await waitFor(() => expect(router.state.location.search).toEqual({ route: 'route-s' }))
    const rows = screen.getAllByRole('row')
    expect(rows.slice(2).map((x) => cells(x)[0])).toEqual(['Red Bluff Battery', 'All batteries'])
    expect(cells(rows.at(-1)!).slice(2, 5)).toEqual(['455.05', '1,502.80', '3,120'])

    await userEvent.selectOptions(screen.getByLabelText('Route'), 'No route')
    await waitFor(() => expect(screen.getAllByRole('row').slice(2).map((x) => cells(x)[0])).toEqual(['Dry Fork Battery', 'All batteries']))
  })

  it('says when there are no batteries, and shows a failure', async () => {
    answerProductionMonth(productionMonth({ batteries: [] }))
    const view = renderWithProviders(<ProductionPage />, at())
    expect(await screen.findByText('There are no batteries yet.')).toBeInTheDocument()
    view.unmount()

    server.use(http.get('*/api/app/production/month', () => HttpResponse.json({ error: { message: 'The server is busy.' } }, { status: 500 })))
    renderWithProviders(<ProductionPage />, at())
    expect(await screen.findByText('The server is busy.')).toBeInTheDocument()
  })
})
