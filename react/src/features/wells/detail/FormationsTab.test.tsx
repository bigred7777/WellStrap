import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http } from 'msw'
import { describe, expect, it } from 'vitest'
import { answerLists, refusal } from '@/features/setup/testData'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { canAll, canEdit, viewOnly } from '../testData'
import { FormationsTab } from './FormationsTab'
import { wellPath } from '../surveys/testData'
import { answerWellDetail, recordChanges, wellDetailWith } from './testData'

const at = { route: '/wells/well-1/formations' }

describe('FormationsTab', () => {
  it('says nothing is recorded yet and offers the first action', async () => {
    answerWellDetail(wellDetailWith((x) => (x.wellbores[0].formationTops = [])))
    renderWithProviders(<FormationsTab />, { ...canEdit, ...at })

    expect(await screen.findByText('No formation tops are recorded for this well yet.')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Add a formation top' })).toBeInTheDocument()
  })

  it('shows true vertical depth of each top when the wellbore has a path', async () => {
    answerWellDetail(
      wellDetailWith((x) => {
        x.wellbores[0].path = wellPath()
        Object.assign(x.wellbores[0].formationTops[0], { topTvd: 4188.3, bottomTvd: null, tvdIsProjected: false })
      }),
    )
    renderWithProviders(<FormationsTab />, { ...viewOnly, ...at })
    const head = await screen.findByRole('columnheader', { name: /TVD \(ft\)/ })
    expect(head).toHaveAttribute('title', 'True vertical depth, from the definitive survey.')
    expect(within(screen.getAllByRole('row')[1]).getAllByRole('cell')[3]).toHaveTextContent('4,188')
  })

  it('lists its records with depths in feet', async () => {
    answerWellDetail()
    renderWithProviders(<FormationsTab />, { ...viewOnly, ...at })

    const rows = await screen.findAllByRole('row')
    expect(within(rows[0]).getAllByRole('columnheader').map((x) => x.textContent)).toEqual(['Formation', 'Top (ft)', 'Bottom (ft)', 'Comments'])
    expect(within(rows[1]).getAllByRole('cell').map((x) => x.textContent)).toEqual(['San Andres', '4,700', '', ''])
  })

  it('adds, edits and deletes through its dialog', async () => {
    answerWellDetail()
    answerLists()
    const sent = recordChanges()
    renderWithProviders(<FormationsTab />, { ...canAll, ...at })

    await userEvent.click(await screen.findByRole('button', { name: 'Add a formation top' }))
    let dialog = await screen.findByRole('dialog')
    await waitFor(() =>
      expect(within(within(dialog).getByLabelText('Formation')).getAllByRole('option').map((x) => x.textContent)).toEqual(['San Andres', 'Wolfcamp']),
    )
    await userEvent.selectOptions(within(dialog).getByLabelText('Formation'), 'Wolfcamp')
    await userEvent.type(within(dialog).getByLabelText('Top (ft)'), '7750')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())

    await userEvent.click(screen.getByRole('button', { name: 'Edit San Andres top' }))
    dialog = await screen.findByRole('dialog')
    await waitFor(() => expect(within(dialog).getByLabelText('Formation')).toHaveValue('item-8-1'))
    await userEvent.type(within(dialog).getByLabelText('Bottom (ft)'), '5900')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())

    await userEvent.click(screen.getByRole('button', { name: 'Delete San Andres top' }))
    await userEvent.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Delete' }))
    await waitFor(() => expect(sent).toHaveLength(3))

    expect(sent).toEqual([
      { method: 'POST', path: 'formation-top', body: { wellboreId: 'wb-1', formationId: 'item-8-2', top: 7750, bottom: null, comments: null } },
      { method: 'PUT', path: 'formation-top/top-1', body: { wellboreId: 'wb-1', formationId: 'item-8-1', top: 4700, bottom: 5900, comments: null } },
      { method: 'DELETE', path: 'formation-top/top-1', body: undefined },
    ])
  })

  it('shows the duplicate refusal beside the formation', async () => {
    answerWellDetail()
    answerLists()
    server.use(
      http.post('*/api/app/well-detail/well-1/formation-top', () =>
        refusal('WellStrap:Formations:Duplicate', 'This wellbore already has a top for that formation.'),
      ),
    )
    renderWithProviders(<FormationsTab />, { ...canEdit, ...at })

    await userEvent.click(await screen.findByRole('button', { name: 'Add a formation top' }))
    const dialog = await screen.findByRole('dialog')
    await waitFor(() => expect(within(dialog).getByRole('button', { name: 'Save' })).toBeEnabled())
    await userEvent.type(within(dialog).getByLabelText('Top (ft)'), '4700')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))

    expect(await within(dialog).findByRole('alert')).toHaveTextContent('This wellbore already has a top for that formation.')
    expect(within(dialog).getAllByRole('alert')).toHaveLength(1)
  })

  it('hides actions without the edit permission', async () => {
    answerWellDetail()
    renderWithProviders(<FormationsTab />, { ...viewOnly, ...at })
    await screen.findAllByRole('row')
    expect(screen.queryAllByRole('button')).toHaveLength(0)
    expect(screen.queryByRole('columnheader', { name: 'Actions' })).not.toBeInTheDocument()
  })
})
