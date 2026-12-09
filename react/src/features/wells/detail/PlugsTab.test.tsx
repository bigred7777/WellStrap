import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { answerLists } from '@/features/setup/testData'
import { renderWithProviders } from '@/test/render'
import { canAll, canEdit, viewOnly } from '../testData'
import { PlugsTab } from './PlugsTab'
import { wellPath } from '../surveys/testData'
import { answerWellDetail, recordChanges, wellDetailWith } from './testData'

const at = { route: '/wells/well-1/plugs' }
const cells = (row: HTMLElement) => within(row).getAllByRole('cell').map((x) => x.textContent)

describe('PlugsTab', () => {
  it('says nothing is recorded yet and offers the first action', async () => {
    answerWellDetail(wellDetailWith((x) => (x.wellbores[0].plugs = [])))
    renderWithProviders(<PlugsTab />, { ...canEdit, ...at })

    expect(await screen.findByText('No plugs or junk are recorded for this well yet.')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Add a plug or junk' })).toBeInTheDocument()
    expect(screen.queryByLabelText('Show removed')).not.toBeInTheDocument()
  })

  it('lists its records with depths in feet', async () => {
    answerWellDetail()
    renderWithProviders(<PlugsTab />, { ...viewOnly, ...at })

    const rows = await screen.findAllByRole('row')
    expect(within(rows[0]).getAllByRole('columnheader').map((x) => x.textContent)).toEqual([
      'What', 'Top (ft)', 'Bottom (ft)', 'Diameter (in)', 'Set', 'Removed', 'Comments',
    ])
    expect(cells(rows[1])).toEqual(['Cast iron bridge plug', '8,300', '8,302', '4.75', 'Jun 14, 2018', '', 'Set above the old perforations.'])
  })

  it('shows true vertical depth when the wellbore has a path, and none when it has not', async () => {
    answerWellDetail(
      wellDetailWith((x) => {
        x.wellbores[0].path = wellPath({ fromInclinationOnly: true, hasPositions: false })
        x.wellbores[0].plugs.forEach((plug) => Object.assign(plug, { topTvd: 8521.7, bottomTvd: null, tvdIsProjected: false }))
      }),
    )
    const view = renderWithProviders(<PlugsTab />, { ...viewOnly, ...at })
    const head = await screen.findByRole('columnheader', { name: /TVD \(ft\)/ })
    expect(head).toHaveAttribute('title', 'True vertical depth, worked out from inclination only.')
    expect(screen.getByRole('cell', { name: '8,522' })).toBeInTheDocument()
    view.unmount()

    answerWellDetail(wellDetailWith(() => undefined))
    renderWithProviders(<PlugsTab />, { ...viewOnly, ...at })
    await screen.findAllByRole('row')
    expect(screen.queryByRole('columnheader', { name: /TVD/ })).not.toBeInTheDocument()
  })

  it('shows plugs in the hole first and removed ones on request', async () => {
    answerWellDetail()
    renderWithProviders(<PlugsTab />, { ...viewOnly, ...at })

    expect(await screen.findAllByRole('row')).toHaveLength(2)
    expect(screen.getByText('1 removed item is not shown.')).toBeInTheDocument()

    await userEvent.click(screen.getByLabelText('Show removed'))
    const rows = screen.getAllByRole('row')
    expect(rows).toHaveLength(3)
    // The removed cement plug is shallower, but what is in the hole still comes first.
    expect(cells(rows[1])[0]).toBe('Cast iron bridge plug')
    expect(cells(rows[2])).toEqual(['Cement plug', '4,000', '4,100', '', 'Dec 1, 2014', 'Jan 5, 2015', 'Drilled out.'])
    expect(screen.queryByText(/not shown/)).not.toBeInTheDocument()
  })

  it('adds, edits and deletes through its dialog', async () => {
    answerWellDetail()
    answerLists()
    const sent = recordChanges()
    renderWithProviders(<PlugsTab />, { ...canAll, ...at })

    await userEvent.click(await screen.findByRole('button', { name: 'Add a plug or junk' }))
    let dialog = await screen.findByRole('dialog')
    await waitFor(() =>
      expect(within(within(dialog).getByLabelText('What it is')).getAllByRole('option').map((x) => x.textContent)).toEqual([
        'Cement plug', 'Cast iron bridge plug',
      ]),
    )
    await userEvent.selectOptions(within(dialog).getByLabelText('What it is'), 'Cast iron bridge plug')
    await userEvent.type(within(dialog).getByLabelText('Top (ft)'), '7900')
    expect(within(dialog).getByLabelText('Blocks the wellbore')).toBeChecked()
    expect(within(dialog).getByLabelText('Bottom (ft)')).not.toBeRequired()
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())

    await userEvent.click(screen.getByRole('button', { name: 'Edit cast iron bridge plug at 8,300 to 8,302 ft' }))
    dialog = await screen.findByRole('dialog')
    await waitFor(() => expect(within(dialog).getByLabelText('What it is')).toHaveValue('pt-cibp'))
    await userEvent.type(within(dialog).getByLabelText('Date removed'), '2024-09-30')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())

    await userEvent.click(screen.getByRole('button', { name: 'Delete cast iron bridge plug at 8,300 to 8,302 ft' }))
    dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByRole('heading', { name: 'Delete the cast iron bridge plug at 8,300 to 8,302 ft?' })).toBeInTheDocument()
    await userEvent.click(within(dialog).getByRole('button', { name: 'Delete' }))
    await waitFor(() => expect(sent).toHaveLength(3))

    expect(sent[0]).toEqual({
      method: 'POST',
      path: 'plug',
      body: {
        wellboreId: 'wb-1', plugTypeId: 'pt-cibp', top: 7900, bottom: null, diameter: null, blocksWellbore: true,
        setDate: null, removedDate: null, comments: null,
      },
    })
    expect(sent[1]).toMatchObject({ method: 'PUT', path: 'plug/plug-1', body: { plugTypeId: 'pt-cibp', top: 8300, bottom: 8302, setDate: '2018-06-14', removedDate: '2024-09-30' } })
    expect(sent[2]).toEqual({ method: 'DELETE', path: 'plug/plug-1', body: undefined })
  })

  it('hides actions without the edit permission', async () => {
    answerWellDetail()
    renderWithProviders(<PlugsTab />, { ...viewOnly, ...at })
    await screen.findAllByRole('row')
    expect(screen.queryAllByRole('button')).toHaveLength(0)
    expect(screen.queryByRole('columnheader', { name: 'Actions' })).not.toBeInTheDocument()
  })
})
