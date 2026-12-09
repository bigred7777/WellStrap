import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http } from 'msw'
import { describe, expect, it } from 'vitest'
import { refusal } from '@/features/setup/testData'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { canAll, canEdit, viewOnly } from '../testData'
import { PerforationsTab } from './PerforationsTab'
import { wellPath } from '../surveys/testData'
import { answerWellDetail, recordChanges, wellDetailWith } from './testData'

const at = { route: '/wells/well-1/perforations' }
const cells = (row: HTMLElement) => within(row).getAllByRole('cell').map((x) => x.textContent)

describe('PerforationsTab', () => {
  it('says nothing is recorded yet and offers the first action', async () => {
    answerWellDetail(wellDetailWith((x) => (x.wellbores[0].completions[0].perforations = [])))
    renderWithProviders(<PerforationsTab />, { ...canEdit, ...at })

    expect(await screen.findByText('No perforations are recorded for this well yet.')).toBeInTheDocument()
    expect(within(screen.getByRole('region', { name: 'Completion 1 · San Andres' })).getByRole('button', { name: 'Add perforations' })).toBeInTheDocument()
  })

  it('shows true vertical depth beside measured depth when the wellbore has a path, and marks what is projected', async () => {
    answerWellDetail(
      wellDetailWith((x) => {
        x.wellbores[0].path = wellPath()
        const [first, second] = x.wellbores[0].completions[0].perforations
        Object.assign(first, { topTvd: 7972.4, bottomTvd: 7973.2, tvdIsProjected: false })
        Object.assign(second, { topTvd: 7973.2, bottomTvd: 7973.2, tvdIsProjected: true })
      }),
    )
    renderWithProviders(<PerforationsTab />, { ...viewOnly, ...at })

    const table = (await screen.findAllByRole('table'))[0]
    const rows = within(table).getAllByRole('row')
    expect(within(rows[0]).getAllByRole('columnheader').map((x) => x.textContent).slice(0, 3)).toEqual(['Top (ft)', 'Bottom (ft)', 'TVD (ft)'])
    expect(screen.getByText('7,972 to 7,973')).toBeInTheDocument()
    const projected = screen.getByText('projected')
    expect(projected.closest('tr')).toHaveTextContent('7,973 projected')
  })

  it('has no TVD column on a wellbore without a path', async () => {
    answerWellDetail(wellDetailWith(() => undefined))
    renderWithProviders(<PerforationsTab />, { ...viewOnly, ...at })
    await screen.findAllByRole('table')
    expect(screen.queryByRole('columnheader', { name: /TVD/ })).not.toBeInTheDocument()
  })

  it('shows open and closed perforations apart, per completion', async () => {
    answerWellDetail(
      wellDetailWith((x) => {
        const first = x.wellbores[0].completions[0]
        x.wellbores[0].completions.push({
          ...first,
          id: 'comp-2',
          number: 2,
          name: 'Glorieta',
          strings: [],
          fluidLevels: [],
          perforations: [{ ...first.perforations[1], id: 'perf-3', completionId: 'comp-2', top: 5200, bottom: 5260, isOpenHole: true }],
        })
      }),
    )
    renderWithProviders(<PerforationsTab />, { ...viewOnly, ...at })

    const open = await screen.findByRole('table', { name: 'Open perforations of Completion 1 · San Andres' })
    const closed = screen.getByRole('table', { name: 'Closed perforations of Completion 1 · San Andres' })
    expect(within(open).getAllByRole('row')).toHaveLength(2)
    expect(cells(within(open).getAllByRole('row')[1])).toEqual(['8,450', '8,500', '', 'Jun 20, 2018', '', '', '', ''])
    expect(cells(within(closed).getAllByRole('row')[1])).toEqual(['8,320', '8,380', 'Lower', 'Mar 2, 2010', 'Jun 14, 2018', '4', '240', 'Squeezed.'])

    const other = screen.getByRole('region', { name: 'Completion 2 · Glorieta' })
    expect(within(other).getByRole('table', { name: 'Open perforations of Completion 2 · Glorieta' })).toBeInTheDocument()
    expect(within(other).getByText('Open hole')).toBeInTheDocument()
    expect(within(other).queryByRole('table', { name: /^Closed/ })).not.toBeInTheDocument()
  })

  it('lists its records with depths in feet', async () => {
    answerWellDetail()
    renderWithProviders(<PerforationsTab />, { ...viewOnly, ...at })

    const open = await screen.findByRole('table', { name: 'Open perforations of Completion 1 · San Andres' })
    expect(within(open).getAllByRole('columnheader').map((x) => x.textContent)).toEqual([
      'Top (ft)', 'Bottom (ft)', 'Name', 'Opened', 'Closed', 'Shots per foot', 'Shots', 'Comments',
    ])
  })

  it('adds, edits and deletes through its dialog', async () => {
    answerWellDetail()
    const sent = recordChanges()
    renderWithProviders(<PerforationsTab />, { ...canAll, ...at })

    await userEvent.click(await screen.findByRole('button', { name: 'Add perforations' }))
    let dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByText('Completion 1 · San Andres')).toBeInTheDocument()
    await userEvent.type(within(dialog).getByLabelText('Top (ft)'), '8100')
    await userEvent.type(within(dialog).getByLabelText('Bottom (ft)'), '8140')
    await userEvent.type(within(dialog).getByLabelText('Date opened'), '2024-03-09')
    await userEvent.type(within(dialog).getByLabelText('Shots per foot'), '6')
    await userEvent.click(within(dialog).getByLabelText(/Open hole/))
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())

    await userEvent.click(screen.getByRole('button', { name: 'Edit perforations 8,450 to 8,500 ft' }))
    dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByLabelText('Date opened')).toHaveValue('2018-06-20')
    await userEvent.type(within(dialog).getByLabelText('Date closed'), '2025-01-15')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())

    await userEvent.click(screen.getByRole('button', { name: 'Delete perforations 8,320 to 8,380 ft' }))
    await userEvent.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Delete' }))
    await waitFor(() => expect(sent).toHaveLength(3))

    expect(sent[0]).toEqual({
      method: 'POST',
      path: 'perforation',
      body: {
        completionId: 'comp-1', top: 8100, bottom: 8140, openedDate: '2024-03-09', closedDate: null, isOpenHole: true,
        shotsPerFoot: 6, totalShots: null, holeDiameter: null, gunType: null, name: null, comments: null,
      },
    })
    expect(sent[1]).toMatchObject({ method: 'PUT', path: 'perforation/perf-2', body: { top: 8450, bottom: 8500, closedDate: '2025-01-15', isOpenHole: false } })
    expect(sent[2]).toEqual({ method: 'DELETE', path: 'perforation/perf-1', body: undefined })
  })

  it('shows the closed-before-opened refusal beside the date closed', async () => {
    answerWellDetail()
    server.use(
      http.put('*/api/app/well-detail/well-1/perforation/perf-2', () =>
        refusal('WellStrap:Perforations:ClosedBeforeOpened', 'The date closed cannot be before the date opened.'),
      ),
    )
    renderWithProviders(<PerforationsTab />, { ...canEdit, ...at })

    await userEvent.click(await screen.findByRole('button', { name: 'Edit perforations 8,450 to 8,500 ft' }))
    const dialog = await screen.findByRole('dialog')
    await userEvent.type(within(dialog).getByLabelText('Date closed'), '2017-01-15')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))

    const alert = await within(dialog).findByRole('alert')
    expect(alert).toHaveTextContent('The date closed cannot be before the date opened.')
    expect(within(dialog).getByLabelText('Date closed').parentElement).toContainElement(alert)
  })

  it('hides actions without the edit permission', async () => {
    answerWellDetail()
    renderWithProviders(<PerforationsTab />, { ...viewOnly, ...at })
    await screen.findByRole('table', { name: 'Open perforations of Completion 1 · San Andres' })
    expect(screen.queryAllByRole('button')).toHaveLength(0)
    expect(screen.queryByRole('columnheader', { name: 'Actions' })).not.toBeInTheDocument()
  })
})
