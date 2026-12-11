import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { ReportsPage } from './ReportsPage'
import { reportGroups } from './api'
import { answerReports, canReport, info, reportList } from './testData'

describe('ReportsPage', () => {
  it('lists the reports by group, in the order people reach for them, each with what it is', async () => {
    answerReports()
    renderWithProviders(<ReportsPage />, { ...canReport, route: '/reports' })

    const groups = await screen.findAllByRole('region')
    expect(groups.map((x) => x.getAttribute('aria-label'))).toEqual(['Battery production', 'Well production', 'Injection', 'Wells', 'Downhole'])

    const battery = within(groups[0])
    expect(battery.getAllByRole('link').map((x) => x.textContent)).toEqual(['Daily production', 'Stock on hand'])
    expect(battery.getByRole('link', { name: 'Daily production' })).toHaveAttribute('href', '/reports/daily-production')
    expect(battery.getByText("Each battery's oil, water and gas per day, with comments.")).toBeInTheDocument()
  })

  it('puts the job cost reports, when the server lists them, in a group of their own after Wells', async () => {
    answerReports()
    server.use(
      http.get('*/api/app/reports', () =>
        HttpResponse.json([
          ...reportList(),
          info('job-cost-summary', { group: reportGroups.jobCosts, title: 'Job cost summary', description: "Each job's AFE, what it has cost and what remains." }),
        ]),
      ),
    )
    renderWithProviders(<ReportsPage />, { ...canReport, route: '/reports' })

    const groups = await screen.findAllByRole('region')
    expect(groups.map((x) => x.getAttribute('aria-label'))).toEqual(['Battery production', 'Well production', 'Injection', 'Wells', 'Job costs', 'Downhole'])
    expect(within(groups[4]).getByRole('link', { name: 'Job cost summary' })).toHaveAttribute('href', '/reports/job-cost-summary')
  })

  it('puts the drilling reports in a group of their own after Job costs', async () => {
    answerReports()
    server.use(
      http.get('*/api/app/reports', () =>
        HttpResponse.json([...reportList(), info('bit-record', { group: reportGroups.drilling, title: 'Bit record', description: 'Each bit of each drilling job.' })]),
      ),
    )
    renderWithProviders(<ReportsPage />, { ...canReport, route: '/reports' })

    const groups = await screen.findAllByRole('region')
    expect(groups.map((x) => x.getAttribute('aria-label'))).toEqual(['Battery production', 'Well production', 'Injection', 'Wells', 'Drilling', 'Downhole'])
    expect(within(groups[4]).getByRole('link', { name: 'Bit record' })).toHaveAttribute('href', '/reports/bit-record')
  })

  it('puts the regulatory reports in a group of their own after Injection', async () => {
    answerReports()
    server.use(
      http.get('*/api/app/reports', () =>
        HttpResponse.json([
          ...reportList(),
          info('regulatory-oil', { group: reportGroups.regulatory, title: 'Monthly oil statement', description: 'Oil for each regulatory ID and battery.' }),
        ]),
      ),
    )
    renderWithProviders(<ReportsPage />, { ...canReport, route: '/reports' })

    const groups = await screen.findAllByRole('region')
    expect(groups.map((x) => x.getAttribute('aria-label'))).toEqual(['Battery production', 'Well production', 'Injection', 'Regulatory', 'Wells', 'Downhole'])
    expect(within(groups[3]).getByRole('link', { name: 'Monthly oil statement' })).toHaveAttribute('href', '/reports/regulatory-oil')
  })

  it('finds a report by its title or by what it says it is', async () => {
    answerReports()
    renderWithProviders(<ReportsPage />, { ...canReport, route: '/reports' })
    const find = await screen.findByLabelText('Find a report')

    await userEvent.type(find, 'tank')
    expect(screen.getAllByRole('link').map((x) => x.textContent)).toEqual(['Stock on hand'])
    expect(screen.getAllByRole('region')).toHaveLength(1)

    await userEvent.clear(find)
    await userEvent.type(find, 'WELL LIST')
    expect(screen.getAllByRole('link').map((x) => x.textContent)).toEqual(['Well list'])

    await userEvent.clear(find)
    await userEvent.type(find, 'zzz')
    expect(screen.getByText('No report matches "zzz".')).toBeInTheDocument()
  })

  it('says so when the user may run no reports, and shows a failure to load', async () => {
    server.use(http.get('*/api/app/reports', () => HttpResponse.json([])))
    const none = renderWithProviders(<ReportsPage />, { ...canReport, route: '/reports' })
    expect(await screen.findByText(/There are no reports you can run/)).toBeInTheDocument()
    none.unmount()

    server.use(http.get('*/api/app/reports', () => HttpResponse.json({ error: { message: 'The reports could not be listed.' } }, { status: 500 })))
    renderWithProviders(<ReportsPage />, { ...canReport, route: '/reports' })
    expect(await screen.findByText('The reports could not be listed.')).toBeInTheDocument()
  })
})
