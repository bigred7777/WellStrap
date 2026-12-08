import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { answerLists, refusal } from '@/features/setup/testData'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { canAll, canEdit, viewOnly } from '../testData'
import { todayIso } from '../format'
import { StringsTab } from './StringsTab'
import { answerWellDetail, wellDetail } from './testData'

const at = { route: '/wells/well-1/strings' }

/** The well with no strings anywhere. */
function bare() {
  const detail = wellDetail()
  detail.wellbores[0].strings = []
  detail.wellbores[0].completions[0].strings = []
  return detail
}

/** Records every change the page sends, answering each with the well as it was. */
function recordChanges() {
  const sent: { method: string; path: string; body: unknown }[] = []
  const record = async ({ request }: { request: Request }) => {
    const url = new URL(request.url)
    const text = await request.text()
    sent.push({
      method: request.method,
      path: url.pathname.replace('/api/app/well-detail/well-1/', '') + url.search,
      body: text ? JSON.parse(text) : undefined,
    })
    return HttpResponse.json(wellDetail())
  }
  server.use(
    http.post('*/api/app/well-detail/well-1/*', record),
    http.put('*/api/app/well-detail/well-1/*', record),
    http.delete('*/api/app/well-detail/well-1/*', record),
  )
  return sent
}

describe('StringsTab', () => {
  it('says no strings are recorded and offers "Run a string"', async () => {
    answerWellDetail(bare())
    renderWithProviders(<StringsTab />, { ...canEdit, ...at })

    expect(await screen.findByText('No strings are recorded for this well yet.')).toBeInTheDocument()
    expect(screen.getByText('No casing or liner is recorded for this wellbore.')).toBeInTheDocument()
    expect(screen.getByText('No tubing or rods are recorded for this completion.')).toBeInTheDocument()
    expect(screen.getAllByRole('button', { name: 'Run a string' })).toHaveLength(2)
    expect(screen.queryByLabelText('Show pulled strings')).not.toBeInTheDocument()
  })

  it('groups casing under its wellbore and tubing and rods under their completion', async () => {
    answerWellDetail()
    renderWithProviders(<StringsTab />, { ...viewOnly, ...at })

    const bore = await screen.findByRole('region', { name: 'Wellbore 1 · Original hole' })
    expect(within(bore).getAllByRole('article').map((x) => x.getAttribute('aria-label'))).toEqual([
      'Production casing, run Mar 1, 2010',
      'Surface casing, run Feb 10, 2010',
    ])
    const completion = screen.getByRole('region', { name: 'Completion 1 · San Andres' })
    expect(within(completion).getAllByRole('article').map((x) => x.getAttribute('aria-label'))).toEqual([
      'Rods, run Aug 13, 2019',
      'Tubing, run Aug 12, 2019',
    ])
    expect(within(bore).queryByText('Tubing')).not.toBeInTheDocument()
  })

  it('lists components top to bottom with top and bottom depths', async () => {
    answerWellDetail()
    renderWithProviders(<StringsTab />, { ...viewOnly, ...at })

    const tubing = await screen.findByRole('article', { name: 'Tubing, run Aug 12, 2019' })
    expect(within(tubing).getByText('0 to 8,107.2 ft')).toBeInTheDocument()
    const rows = within(tubing).getAllByRole('row')
    expect(within(rows[0]).getAllByRole('columnheader').map((x) => x.textContent)).toEqual([
      'Component', 'Qty', 'Length (ft)', 'OD (in)', 'ID (in)', 'Weight (lb/ft)', 'Grade', 'Top (ft)', 'Bottom (ft)',
    ])
    expect(within(rows[1]).getAllByRole('cell').map((x) => x.textContent)).toEqual([
      'Tubing', '261', '8,100', '2.875', '2.441', '6.5', 'J-55', '0', '8,100',
    ])
    expect(within(rows[2]).getAllByRole('cell').map((x) => x.textContent)).toEqual([
      'PackerBaker AS-1X', '1', '7.2', '4.625', '', '', '', '8,100', '8,107.2',
    ])

    await userEvent.click(within(tubing).getByRole('button', { name: 'Hide components' }))
    expect(within(tubing).queryByRole('table')).not.toBeInTheDocument()
    expect(within(tubing).getByRole('button', { name: 'Show components (2)' })).toHaveAttribute('aria-expanded', 'false')
  })

  it('hides pulled strings until "Show pulled strings" is ticked', async () => {
    answerWellDetail()
    renderWithProviders(<StringsTab />, { ...viewOnly, ...at })

    const completion = await screen.findByRole('region', { name: 'Completion 1 · San Andres' })
    expect(within(completion).queryByRole('article', { name: 'Tubing, run Mar 5, 2010' })).not.toBeInTheDocument()
    expect(within(completion).getByText('1 pulled string is not shown.')).toBeInTheDocument()

    await userEvent.click(screen.getByLabelText('Show pulled strings'))
    const old = within(completion).getByRole('article', { name: 'Tubing, run Mar 5, 2010' })
    expect(within(old).getByText('Pulled Aug 12, 2019')).toBeInTheDocument()
    expect(within(completion).queryByText(/not shown/)).not.toBeInTheDocument()
    // A pulled string starts closed, and what is in the hole stays first.
    expect(within(old).getByRole('button', { name: 'Show components (1)' })).toBeInTheDocument()
    expect(within(completion).getAllByRole('article')[2]).toBe(old)
  })

  it('offers casing types for a wellbore and tubing and rod types for a completion', async () => {
    answerWellDetail()
    answerLists()
    const sent = recordChanges()
    renderWithProviders(<StringsTab />, { ...canEdit, ...at })

    const bore = await screen.findByRole('region', { name: 'Wellbore 1 · Original hole' })
    await userEvent.click(within(bore).getAllByRole('button', { name: 'Run a string' })[0])
    let dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByText('Wellbore 1 · Original hole')).toBeInTheDocument()
    await waitFor(() =>
      expect(within(within(dialog).getByLabelText('String type')).getAllByRole('option').map((x) => x.textContent)).toEqual([
        'Surface casing', 'Production casing', 'Production liner',
      ]),
    )
    await userEvent.selectOptions(within(dialog).getByLabelText('String type'), 'Production liner')
    expect(within(dialog).getByLabelText('Date run')).toHaveValue(todayIso())
    expect(within(dialog).getByLabelText('Date run')).toHaveAttribute('max', todayIso())
    await userEvent.clear(within(dialog).getByLabelText('Top depth (ft)'))
    await userEvent.type(within(dialog).getByLabelText('Top depth (ft)'), '8200')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Run string' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())

    const completion = screen.getByRole('region', { name: 'Completion 1 · San Andres' })
    await userEvent.click(within(completion).getByRole('button', { name: 'Run a string' }))
    dialog = await screen.findByRole('dialog')
    await waitFor(() =>
      expect(within(within(dialog).getByLabelText('String type')).getAllByRole('option').map((x) => x.textContent)).toEqual([
        'Tubing', 'Rods',
      ]),
    )

    expect(sent).toEqual([
      {
        method: 'POST',
        path: 'run-string',
        body: {
          stringTypeId: 'sty-liner', runDate: todayIso(), topDepth: 8200, comments: null,
          wellboreId: 'wb-1', completionId: null, copyComponentsFromStringId: null,
        },
      },
    ])
  })

  it('offers to copy the components of the string just pulled', async () => {
    answerWellDetail()
    answerLists()
    const sent = recordChanges()
    renderWithProviders(<StringsTab />, { ...canEdit, ...at })

    const completion = await screen.findByRole('region', { name: 'Completion 1 · San Andres' })
    await userEvent.click(within(completion).getByRole('button', { name: 'Run a string' }))
    const dialog = await screen.findByRole('dialog')
    const copy = within(dialog).getByLabelText('Copy components from')
    // The string just pulled comes first; rods are not offered for a tubing string.
    await waitFor(() =>
      expect(within(copy).getAllByRole('option').map((x) => x.textContent)).toEqual([
        'Start with no components',
        'Tubing run Mar 5, 2010, pulled Aug 12, 2019',
        'Tubing run Aug 12, 2019',
      ]),
    )
    await userEvent.selectOptions(copy, 'Tubing run Mar 5, 2010, pulled Aug 12, 2019')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Run string' }))
    await waitFor(() => expect(sent).toHaveLength(1))

    expect(sent[0].body).toMatchObject({ stringTypeId: 'sty-tbg', completionId: 'comp-1', copyComponentsFromStringId: 'str-tbg-old' })
  })

  it('pulls a string with a date no later than today', async () => {
    answerWellDetail()
    const sent = recordChanges()
    renderWithProviders(<StringsTab />, { ...canEdit, ...at })

    const rods = await screen.findByRole('article', { name: 'Rods, run Aug 13, 2019' })
    await userEvent.click(within(rods).getByRole('button', { name: 'Pull string' }))
    const dialog = await screen.findByRole('dialog')
    const date = within(dialog).getByLabelText('Date pulled')
    expect(date).toHaveValue(todayIso())
    expect(date).toHaveAttribute('max', todayIso())
    expect(date).toHaveAttribute('min', '2019-08-13')
    await userEvent.clear(date)
    await userEvent.type(date, '2024-05-02')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Pull string' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())

    expect(sent).toEqual([{ method: 'POST', path: 'pull-string/str-rods', body: { pulledDate: '2024-05-02' } }])
  })

  it('offers no "Pull string" for a string that is already pulled', async () => {
    answerWellDetail()
    renderWithProviders(<StringsTab />, { ...canEdit, ...at })

    await userEvent.click(await screen.findByLabelText('Show pulled strings'))
    const old = screen.getByRole('article', { name: 'Tubing, run Mar 5, 2010' })
    expect(within(old).queryByRole('button', { name: 'Pull string' })).not.toBeInTheDocument()
    expect(within(old).getByRole('button', { name: 'Edit' })).toBeInTheDocument()
  })

  it('shows the overlap refusal from the server in the dialog', async () => {
    answerWellDetail()
    answerLists()
    server.use(
      http.post('*/api/app/well-detail/well-1/run-string', () =>
        refusal('WellStrap:Strings:OverlapsAnotherString', 'Another string of this type was in the hole during that time. Give the earlier string a pulled date first.'),
      ),
    )
    renderWithProviders(<StringsTab />, { ...canEdit, ...at })

    const completion = await screen.findByRole('region', { name: 'Completion 1 · San Andres' })
    await userEvent.click(within(completion).getByRole('button', { name: 'Run a string' }))
    const dialog = await screen.findByRole('dialog')
    await waitFor(() => expect(within(dialog).getByRole('button', { name: 'Run string' })).toBeEnabled())
    await userEvent.click(within(dialog).getByRole('button', { name: 'Run string' }))

    expect(await within(dialog).findByRole('alert')).toHaveTextContent('Another string of this type was in the hole during that time.')
    expect(screen.getByRole('dialog')).toBeInTheDocument()
  })

  it('edits a string, sending its pulled date', async () => {
    answerWellDetail()
    answerLists()
    const sent = recordChanges()
    renderWithProviders(<StringsTab />, { ...canEdit, ...at })

    await userEvent.click(await screen.findByLabelText('Show pulled strings'))
    await userEvent.click(within(screen.getByRole('article', { name: 'Tubing, run Mar 5, 2010' })).getByRole('button', { name: 'Edit' }))
    const dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByLabelText('Date pulled')).toHaveValue('2019-08-12')
    expect(within(dialog).queryByLabelText('Copy components from')).not.toBeInTheDocument()
    await userEvent.clear(within(dialog).getByLabelText('Date pulled'))
    await userEvent.type(within(dialog).getByLabelText('Date pulled'), '2019-08-10')
    await waitFor(() => expect(within(dialog).getByLabelText('String type')).toHaveValue('sty-tbg'))
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(sent).toHaveLength(1))

    expect(sent[0]).toEqual({
      method: 'PUT',
      path: 'string/str-tbg-old',
      body: { stringTypeId: 'sty-tbg', runDate: '2010-03-05', topDepth: 0, comments: null, pulledDate: '2019-08-10' },
    })
  })

  it('moves a component up and down and sends its new position', async () => {
    answerWellDetail()
    const sent = recordChanges()
    renderWithProviders(<StringsTab />, { ...canEdit, ...at })

    const tubing = await screen.findByRole('article', { name: 'Tubing, run Aug 12, 2019' })
    expect(within(tubing).getByRole('button', { name: 'Move Tubing at 0 ft up' })).toBeDisabled()
    expect(within(tubing).getByRole('button', { name: 'Move Packer at 8,100 ft down' })).toBeDisabled()

    await userEvent.click(within(tubing).getByRole('button', { name: 'Move Packer at 8,100 ft up' }))
    await waitFor(() => expect(sent).toHaveLength(1))
    await userEvent.click(within(tubing).getByRole('button', { name: 'Move Tubing at 0 ft down' }))
    await waitFor(() => expect(sent).toHaveLength(2))

    expect(sent).toEqual([
      { method: 'POST', path: 'move-component?stringId=str-tbg&componentId=c-tbg-2', body: { toSequence: 1 } },
      { method: 'POST', path: 'move-component?stringId=str-tbg&componentId=c-tbg-1', body: { toSequence: 2 } },
    ])
  })

  it('deletes a string and a component after asking', async () => {
    answerWellDetail()
    const sent = recordChanges()
    renderWithProviders(<StringsTab />, { ...canAll, ...at })

    const tubing = await screen.findByRole('article', { name: 'Tubing, run Aug 12, 2019' })
    await userEvent.click(within(tubing).getByRole('button', { name: 'Delete Packer at 8,100 ft' }))
    let dialog = await screen.findByRole('dialog')
    expect(sent).toHaveLength(0)
    await userEvent.click(within(dialog).getByRole('button', { name: 'Delete component' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())

    await userEvent.click(within(screen.getByRole('article', { name: 'Rods, run Aug 13, 2019' })).getByRole('button', { name: 'Delete' }))
    dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByText(/pull it instead/)).toBeInTheDocument()
    await userEvent.click(within(dialog).getByRole('button', { name: 'Delete string' }))
    await waitFor(() => expect(sent).toHaveLength(2))

    expect(sent.map((x) => `${x.method} ${x.path}`)).toEqual([
      'DELETE component?stringId=str-tbg&componentId=c-tbg-2',
      'DELETE string/str-rods',
    ])
  })

  it('shows what the server answers after a change', async () => {
    answerWellDetail()
    const after = wellDetail()
    after.wellbores[0].completions[0].strings = after.wellbores[0].completions[0].strings.filter((x) => x.id !== 'str-rods')
    server.use(http.delete('*/api/app/well-detail/well-1/string/str-rods', () => HttpResponse.json(after)))
    renderWithProviders(<StringsTab />, { ...canAll, ...at })

    await userEvent.click(within(await screen.findByRole('article', { name: 'Rods, run Aug 13, 2019' })).getByRole('button', { name: 'Delete' }))
    await userEvent.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Delete string' }))

    await waitFor(() => expect(screen.queryByRole('article', { name: 'Rods, run Aug 13, 2019' })).not.toBeInTheDocument())
    expect(screen.getByRole('article', { name: 'Tubing, run Aug 12, 2019' })).toBeInTheDocument()
  })

  it('hides every action without the edit permission', async () => {
    answerWellDetail()
    const view = renderWithProviders(<StringsTab />, { ...viewOnly, ...at })

    await screen.findByRole('article', { name: 'Tubing, run Aug 12, 2019' })
    for (const name of [/Run a string/, /^Edit/, /Pull string/, /^Delete/, /Add a component/, /^Move/]) {
      expect(screen.queryByRole('button', { name })).not.toBeInTheDocument()
    }
    expect(screen.queryByRole('columnheader', { name: 'Actions' })).not.toBeInTheDocument()
    expect(screen.getAllByRole('button', { name: 'Hide components' }).length).toBeGreaterThan(0)
    view.unmount()

    answerWellDetail()
    renderWithProviders(<StringsTab />, { ...canEdit, ...at })
    await screen.findByRole('article', { name: 'Tubing, run Aug 12, 2019' })
    expect(screen.getAllByRole('button', { name: 'Run a string' })).toHaveLength(2)
    expect(screen.getAllByRole('button', { name: 'Add a component' }).length).toBeGreaterThan(0)
    expect(screen.queryByRole('button', { name: /^Delete/ })).not.toBeInTheDocument()
  })

  it('says so when the records cannot be read', async () => {
    server.use(http.get('*/api/app/well-detail/well-1', () => HttpResponse.json({ error: { message: 'The server is busy.' } }, { status: 500 })))
    renderWithProviders(<StringsTab />, { ...viewOnly, ...at })

    expect(await screen.findByRole('alert')).toHaveTextContent('The server is busy.')
  })
})
