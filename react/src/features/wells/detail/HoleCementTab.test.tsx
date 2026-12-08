import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http } from 'msw'
import { describe, expect, it } from 'vitest'
import { answerLists, refusal } from '@/features/setup/testData'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { canAll, canEdit, viewOnly } from '../testData'
import { HoleCementTab } from './HoleCementTab'
import { answerWellDetail, recordChanges, wellDetailWith } from './testData'

const at = { route: '/wells/well-1/hole' }
const cells = (row: HTMLElement) => within(row).getAllByRole('cell').map((x) => x.textContent)

describe('HoleCementTab', () => {
  it('says nothing is recorded yet and offers the first action', async () => {
    answerWellDetail(
      wellDetailWith((x) => {
        x.wellbores[0].holeSections = []
        x.wellbores[0].cementJobs = []
      }),
    )
    renderWithProviders(<HoleCementTab />, { ...canEdit, ...at })

    expect(await screen.findByText('No hole sections or cement jobs are recorded for this well yet.')).toBeInTheDocument()
    const bore = screen.getByRole('region', { name: 'Wellbore 1 · Original hole' })
    expect(within(bore).getByRole('button', { name: 'Add a hole section' })).toBeInTheDocument()
    expect(within(bore).getByRole('button', { name: 'Add a cement job' })).toBeInTheDocument()
  })

  it('lists its records with depths in feet', async () => {
    answerWellDetail()
    renderWithProviders(<HoleCementTab />, { ...viewOnly, ...at })

    const table = await screen.findByRole('table', { name: 'Hole sections of Wellbore 1 · Original hole' })
    const rows = within(table).getAllByRole('row')
    expect(within(rows[0]).getAllByRole('columnheader').map((x) => x.textContent)).toEqual(['Top (ft)', 'Bottom (ft)', 'Diameter (in)', 'Comments'])
    expect(cells(rows[1])).toEqual(['0', '500', '12.25', ''])
    expect(cells(rows[2])).toEqual(['500', '8,600', '7.875', ''])
  })

  it('shows a cement job with its stages and the string it cemented', async () => {
    answerWellDetail()
    renderWithProviders(<HoleCementTab />, { ...viewOnly, ...at })

    const job = await screen.findByRole('article', { name: 'Cement 0 to 500 ft' })
    expect(within(job).getByText('Surface casing')).toBeInTheDocument()
    expect(within(job).getByText('Top by circulated')).toBeInTheDocument()
    expect(within(job).getByText('Feb 11, 2010')).toBeInTheDocument()
    const rows = within(job).getAllByRole('row')
    expect(cells(rows[1])).toEqual(['Lead', '220', 'C', '12.8', '1.9'])
    expect(cells(rows[2])).toEqual(['Tail', '100', 'C', '14.8', '1.33'])
  })

  it('adds, edits and deletes through its dialog', async () => {
    answerWellDetail()
    answerLists()
    const sent = recordChanges()
    renderWithProviders(<HoleCementTab />, { ...canAll, ...at })

    // A hole section.
    await userEvent.click(await screen.findByRole('button', { name: 'Add a hole section' }))
    let dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByText('Wellbore 1 · Original hole')).toBeInTheDocument()
    await userEvent.type(within(dialog).getByLabelText('Top (ft)'), '8600')
    await userEvent.type(within(dialog).getByLabelText('Bottom (ft)'), '9000')
    await userEvent.type(within(dialog).getByLabelText('Hole diameter (in)'), '4.75')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())

    await userEvent.click(screen.getByRole('button', { name: 'Edit hole section 0 to 500 ft' }))
    dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByLabelText('Hole diameter (in)')).toHaveValue(12.25)
    await userEvent.clear(within(dialog).getByLabelText('Bottom (ft)'))
    await userEvent.type(within(dialog).getByLabelText('Bottom (ft)'), '480')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())

    await userEvent.click(screen.getByRole('button', { name: 'Delete hole section 500 to 8,600 ft' }))
    dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByRole('heading', { name: 'Delete the hole section from 500 to 8,600 ft?' })).toBeInTheDocument()
    await userEvent.click(within(dialog).getByRole('button', { name: 'Delete' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())

    // A cement job with its stages.
    await userEvent.click(screen.getByRole('button', { name: 'Add a cement job' }))
    dialog = await screen.findByRole('dialog')
    expect(within(within(dialog).getByLabelText('String cemented')).getAllByRole('option').map((x) => x.textContent)).toEqual([
      'Not tied to a string', 'Surface casing, run Feb 10, 2010', 'Production casing, run Mar 1, 2010',
    ])
    await userEvent.selectOptions(within(dialog).getByLabelText('String cemented'), 'Production casing, run Mar 1, 2010')
    await userEvent.type(within(dialog).getByLabelText('Top of cement (ft)'), '3400')
    await userEvent.type(within(dialog).getByLabelText('Bottom of cement (ft)'), '8400')
    await waitFor(() => expect(within(within(dialog).getByLabelText('How the top was found')).getAllByRole('option')).toHaveLength(3))
    await userEvent.selectOptions(within(dialog).getByLabelText('How the top was found'), 'Cement bond log')
    expect(within(dialog).getByText('No stages recorded.')).toBeInTheDocument()
    await userEvent.click(within(dialog).getByRole('button', { name: 'Add a stage' }))
    await userEvent.click(within(dialog).getByRole('button', { name: 'Add a stage' }))
    await userEvent.click(within(dialog).getByRole('button', { name: 'Add a stage' }))
    const first = within(dialog).getByRole('group', { name: 'Stage 1' })
    await userEvent.type(within(first).getByLabelText('Sacks'), '450')
    await userEvent.type(within(first).getByLabelText('Class'), 'H')
    const second = within(dialog).getByRole('group', { name: 'Stage 2' })
    expect(within(second).getByLabelText('Stage')).toHaveValue('2')
    await userEvent.type(within(second).getByLabelText('Weight (ppg)'), '15.6')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Remove stage 3' }))
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())

    await userEvent.click(screen.getByRole('button', { name: 'Edit cement 0 to 500 ft' }))
    dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByLabelText('String cemented')).toHaveValue('str-surf')
    expect(within(within(dialog).getByRole('group', { name: 'Stage 2' })).getByLabelText('Sacks')).toHaveValue(100)
    await userEvent.click(within(dialog).getByRole('button', { name: 'Remove stage 1' }))
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())

    await userEvent.click(screen.getByRole('button', { name: 'Delete cement 0 to 500 ft' }))
    await userEvent.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Delete' }))
    await waitFor(() => expect(sent).toHaveLength(6))

    expect(sent).toEqual([
      { method: 'POST', path: 'hole-section', body: { wellboreId: 'wb-1', top: 8600, bottom: 9000, diameter: 4.75, comments: null } },
      { method: 'PUT', path: 'hole-section/hole-1', body: { wellboreId: 'wb-1', top: 0, bottom: 480, diameter: 12.25, comments: null } },
      { method: 'DELETE', path: 'hole-section/hole-2', body: undefined },
      {
        method: 'POST',
        path: 'cement-job',
        body: {
          wellboreId: 'wb-1', stringId: 'str-prod', top: 3400, bottom: 8400, topMethodId: 'ctm-cbl', jobDate: null, comments: null,
          stages: [
            { kind: 1, sacks: 450, cementClass: 'H', slurryWeight: null, yield: null, comments: null },
            { kind: 2, sacks: null, cementClass: null, slurryWeight: 15.6, yield: null, comments: null },
          ],
        },
      },
      {
        method: 'PUT',
        path: 'cement-job/cem-1',
        body: {
          wellboreId: 'wb-1', stringId: 'str-surf', top: 0, bottom: 500, topMethodId: 'ctm-circ', jobDate: '2010-02-11', comments: null,
          stages: [{ kind: 2, sacks: 100, cementClass: 'C', slurryWeight: 14.8, yield: 1.33, comments: null }],
        },
      },
      { method: 'DELETE', path: 'cement-job/cem-1', body: undefined },
    ])
  })

  it('shows the overlap refusal for a hole section beside the depths', async () => {
    answerWellDetail()
    server.use(
      http.post('*/api/app/well-detail/well-1/hole-section', () =>
        refusal('WellStrap:Hole:Overlap', 'That depth range overlaps another hole section of this wellbore.'),
      ),
    )
    renderWithProviders(<HoleCementTab />, { ...canEdit, ...at })

    await userEvent.click(await screen.findByRole('button', { name: 'Add a hole section' }))
    const dialog = await screen.findByRole('dialog')
    await userEvent.type(within(dialog).getByLabelText('Top (ft)'), '400')
    await userEvent.type(within(dialog).getByLabelText('Bottom (ft)'), '900')
    await userEvent.type(within(dialog).getByLabelText('Hole diameter (in)'), '8.75')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))

    const alert = await within(dialog).findByRole('alert')
    expect(alert).toHaveTextContent('That depth range overlaps another hole section of this wellbore.')
    expect(within(dialog).getByLabelText('Top (ft)').parentElement).toContainElement(alert)
    expect(within(dialog).getAllByRole('alert')).toHaveLength(1)
  })

  it('hides actions without the edit permission', async () => {
    answerWellDetail()
    const view = renderWithProviders(<HoleCementTab />, { ...viewOnly, ...at })
    await screen.findByRole('article', { name: 'Cement 0 to 500 ft' })
    expect(screen.queryAllByRole('button')).toHaveLength(0)
    expect(screen.queryByRole('columnheader', { name: 'Actions' })).not.toBeInTheDocument()
    view.unmount()

    answerWellDetail()
    renderWithProviders(<HoleCementTab />, { ...canEdit, ...at })
    expect(await screen.findByRole('button', { name: 'Edit cement 0 to 500 ft' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /^Delete/ })).not.toBeInTheDocument()
  })
})
