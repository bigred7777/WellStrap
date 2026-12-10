import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { answerWellDetail, wellDetail } from '@/features/wells/detail/testData'
import { overview, row } from '@/features/wells/testData'
import { reportDates, reportGroups } from './api'
import { ReportPage } from './ReportPage'
import { answerReports, canReport, info, result } from './testData'

const tally = info('string-tally', {
  group: reportGroups.downhole, title: 'String tally', description: 'One string, joint by joint, with running depths.', dates: reportDates.none,
  filters: [], needsWell: true, needsRecord: 'string', groupLabel: null,
})
const prePull = info('pre-pull', { group: reportGroups.downhole, title: 'Pre-pull', description: 'One page on what is in a well.', dates: reportDates.asOf, filters: [], needsWell: true, groupLabel: null })

function setUp() {
  const asked: string[] = []
  const answers = answerReports(() => result({ info: tally, filtersText: 'Arroyo State # 14H · Tubing run Aug 12, 2019' }))
  server.use(
    http.get('*/api/app/reports', () => HttpResponse.json([tally, prePull])),
    http.get('*/api/app/wells', ({ request }) => {
      const filter = new URL(request.url).searchParams.get('filter') ?? ''
      asked.push(filter)
      const all = [row(1, { id: 'well-1', leaseName: 'Arroyo State', wellNumber: '14H' }), row(2, { id: 'well-2', leaseName: 'Bluff Unit', wellNumber: '3' })]
      const items = all.filter((x) => `${x.leaseName} # ${x.wellNumber}`.toLowerCase().includes(filter.toLowerCase()))
      return HttpResponse.json({ totalCount: items.length, items })
    }),
    http.get('*/api/app/wells/well-1', () => HttpResponse.json(overview())),
  )
  answerWellDetail(wellDetail())
  return { ...answers, asked }
}

const show = (key: string, search = '') => renderWithProviders(<ReportPage />, { ...canReport, route: `/reports/${key}${search}` })

describe('reports about one well', () => {
  it('asks for the well by searching, then for which of its strings, and runs with both', async () => {
    const { runs } = setUp()
    const view = show('string-tally')
    await screen.findByRole('heading', { name: 'String tally' })

    // Nothing can be run until a well and a string are chosen.
    expect(screen.getByRole('button', { name: 'Run' })).toBeDisabled()
    expect(screen.queryByLabelText('String')).not.toBeInTheDocument()

    await userEvent.type(screen.getByLabelText('Well'), 'arroyo')
    await userEvent.click(await screen.findByRole('button', { name: 'Arroyo State # 14H' }))
    expect(screen.getByText('Arroyo State # 14H')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Bluff Unit # 3' })).not.toBeInTheDocument()

    const strings = await screen.findByLabelText('String')
    const options = within(strings).getAllByRole('option').map((x) => x.textContent)
    expect(options[0]).toBe('Choose a string')
    expect(options.length).toBeGreaterThan(1)
    expect(options.slice(1).every((x) => / · run /.test(x ?? ''))).toBe(true)
    expect(screen.getByRole('button', { name: 'Run' })).toBeDisabled()

    await userEvent.selectOptions(strings, within(strings).getAllByRole('option')[1])
    const chosen = (strings as HTMLSelectElement).value
    await userEvent.click(screen.getByRole('button', { name: 'Run' }))

    await waitFor(() => expect(runs).toEqual([{ key: 'string-tally', wellId: 'well-1', recordId: chosen }]))
    expect(view.router.state.location.search).toEqual({ wellId: 'well-1', recordId: chosen, run: 1 })
  })

  it('opens from an address with the well already chosen, named, and lets it be changed', async () => {
    setUp()
    show('pre-pull', '?wellId=well-1&to=2026-12-09')
    await screen.findByRole('heading', { name: 'Pre-pull' })

    expect(await screen.findByText('Arroyo State # 14H')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Run' })).toBeEnabled()
    // A report about a well as a whole asks for no record.
    expect(screen.queryByLabelText('String')).not.toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: 'Change well' }))
    expect(screen.getByLabelText('Well')).toHaveValue('')
    expect(screen.getByRole('button', { name: 'Run' })).toBeDisabled()
  })

  it('says so when no well matches', async () => {
    setUp()
    show('pre-pull')
    await userEvent.type(await screen.findByLabelText('Well'), 'zzz')
    expect(await screen.findByText('No well matches.')).toBeInTheDocument()
  })
})
