import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { ReportsPage } from '../ReportsPage'
import { answerReports, canReport, info, reportList } from '../testData'
import { reportGroups } from '../api'
import { RegulatoryMonthPage } from './RegulatoryMonthPage'
import { empty, march } from './testData'

/** Answers the month asked for, and keeps what was asked. */
function answerMonth(asked: string[] = []) {
  answerReports()
  server.use(
    http.get('*/api/app/regulatory/month', ({ request }) => {
      const url = new URL(request.url)
      asked.push(url.search)
      return HttpResponse.json(url.searchParams.get('month') === '3' ? march : { ...empty, month: Number(url.searchParams.get('month')) })
    }),
  )
  return asked
}

const open = (route = '/reports/regulatory?month=2026-03') => renderWithProviders(<RegulatoryMonthPage />, { ...canReport, route })

describe('RegulatoryMonthPage', () => {
  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['Date'] })
    vi.setSystemTime(new Date('2026-04-06T15:00:00Z'))
  })
  afterEach(() => vi.useRealTimers())

  it('opens on last month and keeps the month and operator chosen in the address', async () => {
    const asked = answerMonth()
    const { router } = open('/reports/regulatory')

    expect(await screen.findByRole('heading', { name: 'March 2026' })).toBeInTheDocument()
    expect(screen.getByLabelText('Month')).toHaveValue('2026-03')
    expect(asked).toEqual(['?year=2026&month=3'])

    await userEvent.selectOptions(screen.getByLabelText('Operator'), 'Juniper Basin Oil')
    // Nothing is asked for until Show is pressed.
    expect(asked).toHaveLength(1)
    await userEvent.click(screen.getByRole('button', { name: 'Show' }))
    await waitFor(() => expect(router.state.location.search).toEqual({ month: '2026-03', operatorId: 'op-1' }))
    await waitFor(() => expect(asked).toEqual(['?year=2026&month=3', '?year=2026&month=3&operatorId=op-1']))
  })

  it('shows the statement: a line for each ID and battery, and totals', async () => {
    answerMonth()
    open()

    const table = await screen.findByRole('table', { name: 'March 2026' })
    const rows = within(table).getAllByRole('row')
    expect(within(rows[1]).getAllByRole('columnheader').map((x) => x.textContent)).toEqual([
      'District', 'Regulatory ID', 'Lease or well', 'Class', 'Battery', 'Opening', 'Production', 'Dispositions', 'No code', 'Closing', 'Production', 'Dispositions', 'No code',
    ])
    const cells = (row: HTMLElement) => within(row).getAllByRole('cell').map((x) => x.textContent)
    expect(rows.slice(2).map(cells)).toEqual([
      ['08', '08412', 'Mesa Verde Unit', 'Oil', 'Mesa Verde Central', '412', '3,180', '2,958', '', '634', '4,870', '4,870', ''],
      ['08', '09177', 'Cottonwood Draw', 'Oil', 'Cottonwood Draw', '220', '1,460', '1,250', '120', '310', '2,110', '2,110', ''],
      ['08', '214377', 'Mesa Verde Gas Unit # 1', 'Gas', 'Mesa Verde Central', '38', '212', '190', '', '60', '18,640', '18,640', ''],
      ['08', 'none', 'Cottonwood Draw # 7', 'Oil', 'Cottonwood Draw', '12', '96', '84', '', '24', '130', '130', ''],
      ['', '', 'Not allocated', '', 'Cottonwood Draw', '0', '0', '0', '', '0', '40', '0', '40'],
      ['Total', '682', '4,948', '4,482', '120', '1,028', '25,790', '25,750', '40'],
    ])
    expect(screen.getByText(/opening plus production less dispositions and no code is closing/)).toBeInTheDocument()
    expect(screen.queryByText(/partial/)).not.toBeInTheDocument()

    // The three reports open on the same month.
    for (const [name, key] of [['Monthly oil statement', 'regulatory-oil'], ['Monthly gas statement', 'regulatory-gas'], ['Dispositions by code', 'regulatory-dispositions']]) {
      expect(screen.getByRole('link', { name })).toHaveAttribute('href', `/reports/${key}?from=2026-03-01&to=2026-03-01&run=1`)
    }
  })

  it('says what is not ready, each count opening its list with a link to where it is put right', async () => {
    answerMonth()
    open()
    const ready = await screen.findByRole('region', { name: 'Ready or not' })

    const closed = within(ready).getByRole('button', { name: /Days not closed/ })
    expect(closed).toHaveTextContent('Days not closed2Cottonwood Draw')
    expect(closed).toHaveAttribute('aria-expanded', 'false')
    await userEvent.click(closed)
    expect(closed).toHaveAttribute('aria-expanded', 'true')
    let list = within(ready).getByRole('list', { name: 'Days not closed' })
    expect(within(list).getByRole('listitem')).toHaveTextContent('Cottonwood Draw: Mar 30 and Mar 31')
    expect(within(list).getByRole('link', { name: 'Cottonwood Draw' })).toHaveAttribute('href', '/production/bat-2/2026-03')

    const loose = within(ready).getByRole('button', { name: /Oil and gas with no code/ })
    expect(loose).toHaveTextContent('Oil and gas with no code120 bbl · 40 MCF')
    await userEvent.click(loose)
    // One list is open at a time.
    expect(closed).toHaveAttribute('aria-expanded', 'false')
    list = within(ready).getByRole('list', { name: 'Oil and gas with no code' })
    expect(within(list).getAllByRole('listitem').map((x) => x.textContent)).toEqual([
      'Cottonwood Draw: 120 bbl of oil on run tickets with no disposition. Open the run tickets',
      'Cottonwood Draw: 40 MCF of gas through meters of type Check, which has no gas code. Give the type a code in Lists',
    ])
    expect(within(list).getByRole('link', { name: 'Open the run tickets' })).toHaveAttribute(
      'href', '/reports/run-tickets?from=2026-03-01&to=2026-03-31&batteryId=bat-2&run=1',
    )
    expect(within(list).getByRole('link', { name: 'Give the type a code in Lists' })).toHaveAttribute('href', '/setup/lists')

    const noId = within(ready).getByRole('button', { name: /Production with no regulatory ID/ })
    expect(noId).toHaveTextContent('Production with no regulatory ID1 wellCottonwood Draw # 7')
    await userEvent.click(noId)
    expect(within(within(ready).getByRole('list', { name: 'Production with no regulatory ID' })).getByRole('link', { name: 'Cottonwood Draw # 7' })).toHaveAttribute('href', '/wells/well-7')

    const unallocated = within(ready).getByRole('button', { name: /Battery days not allocated/ })
    expect(unallocated).toHaveTextContent('Battery days not allocated1Cottonwood Draw')
    await userEvent.click(unallocated)
    expect(within(within(ready).getByRole('list', { name: 'Battery days not allocated' })).getByRole('listitem')).toHaveTextContent('Cottonwood Draw: Mar 9')
    expect(within(ready).getByText(/Nothing here stops the report or the file/)).toBeInTheDocument()
  })

  it('says so when nothing is wrong, when there is nothing in the month, and when the statement is partial', async () => {
    answerReports()
    server.use(http.get('*/api/app/regulatory/month', () => HttpResponse.json({ ...empty, isPartial: true })))
    open('/reports/regulatory?month=2026-02')

    const ready = await screen.findByRole('region', { name: 'Ready or not' })
    expect(within(ready).getByRole('button', { name: /Days not closed/ })).toHaveTextContent('Days not closed0Every day is closed')
    expect(within(ready).getByRole('button', { name: /Oil and gas with no code/ })).toHaveTextContent('Oil and gas with no code0Every volume has a code')
    expect(within(ready).getByRole('button', { name: /Production with no regulatory ID/ })).toHaveTextContent('0 wells')
    expect(within(ready).getByRole('button', { name: /Battery days not allocated/ })).toHaveTextContent('0Every day with figures is allocated')
    expect(within(ready).getByRole('button', { name: /Days not closed/ })).toBeDisabled()
    expect(screen.getByText('Nothing was produced or moved in February 2026.')).toBeInTheDocument()
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
    expect(screen.getByText('This statement is partial. It holds only the wells you can see.')).toBeInTheDocument()
  })

  it('downloads the file for the month and operator shown', async () => {
    answerMonth()
    const asked: string[] = []
    server.use(
      http.get('*/api/app/regulatory/file', ({ request }) => {
        asked.push(new URL(request.url).search)
        return new HttpResponse('Month,District\r\n', { headers: { 'Content-Type': 'text/csv', 'Content-Disposition': 'attachment; filename="regulatory-2026-03.csv"' } })
      }),
    )
    URL.createObjectURL = vi.fn(() => 'blob:file')
    URL.revokeObjectURL = vi.fn()
    const clicked: string[] = []
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
      clicked.push(this.download)
    })
    open('/reports/regulatory?month=2026-03&operatorId=op-1')

    await userEvent.click(await screen.findByRole('button', { name: 'Download file' }))
    await waitFor(() => expect(clicked).toEqual(['regulatory-2026-03.csv']))
    expect(asked).toEqual(['?year=2026&month=3&operatorId=op-1'])
  })

  it('asks for nothing without both Reports and Production', async () => {
    const asked = answerMonth()
    renderWithProviders(<RegulatoryMonthPage />, { grantedPolicies: { 'WellStrap.Reports': true, 'WellStrap.Wells': true }, route: '/reports/regulatory' })
    expect(await screen.findByText('The regulatory month needs the Reports and Production permissions. An administrator decides what your role may see.')).toBeInTheDocument()
    expect(asked).toEqual([])
  })

  it('is linked from the head of the Regulatory group on the Reports page', async () => {
    answerReports()
    server.use(
      http.get('*/api/app/reports', () =>
        HttpResponse.json([...reportList(), info('regulatory-oil', { group: reportGroups.regulatory, title: 'Monthly oil statement', description: 'Oil for each regulatory ID and battery.' })]),
      ),
    )
    renderWithProviders(<ReportsPage />, { ...canReport, route: '/reports' })
    const group = await screen.findByRole('region', { name: 'Regulatory' })
    expect(within(group).getByRole('link', { name: 'Regulatory month' })).toHaveAttribute('href', '/reports/regulatory')
    expect(within(group).getByText(/What is not ready for the month, the statement by regulatory ID, and the file/)).toBeInTheDocument()
  })
})
