import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { ListsPage } from './ListsPage'
import { answerLists, setupGranted } from './testData'

describe('ListsPage', () => {
  it('switches between the twenty lists', async () => {
    answerLists()
    renderWithProviders(<ListsPage />, setupGranted)

    expect(await screen.findByRole('row', { name: /Shut-in/ })).toBeInTheDocument()
    const choice = screen.getByLabelText('List')
    expect(within(choice).getAllByRole('option').map((x) => x.textContent)).toEqual([
      'Statuses', 'Classes', 'Lift types', 'Fields', 'Area offices', 'Superintendents', 'Foremen', 'Engineers', 'Routes', 'Well groups',
      'Formations', 'String types', 'Component types', 'Plug types', 'Cement top methods',
      'Meter types', 'Purchasers and transporters', 'Run ticket dispositions', 'Event reasons', 'Event statuses',
    ])

    await userEvent.selectOptions(choice, 'Foremen')
    expect(await screen.findByRole('row', { name: /Dana Ortiz/ })).toBeInTheDocument()
    expect(screen.queryByRole('row', { name: /Shut-in/ })).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'New foreman' })).toBeInTheDocument()

    await userEvent.selectOptions(choice, 'Lift types')
    expect(await screen.findByRole('row', { name: /Rod pump/ })).toBeInTheDocument()
  })

  it('offers meter types, purchasers and transporters, and run ticket dispositions', async () => {
    answerLists()
    const posted: unknown[] = []
    server.use(
      http.post('*/api/app/lists/item', async ({ request }) => {
        posted.push(await request.json())
        return HttpResponse.json({})
      }),
    )
    renderWithProviders(<ListsPage />, setupGranted)
    await screen.findByRole('row', { name: /Shut-in/ })
    const choice = screen.getByLabelText('List')

    await userEvent.selectOptions(choice, 'Meter types')
    expect(await screen.findByRole('row', { name: /Orifice/ })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'New meter type' })).toBeInTheDocument()

    await userEvent.selectOptions(choice, 'Purchasers and transporters')
    expect(await screen.findByRole('row', { name: /Plains Transport/ })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'New purchaser or transporter' })).toBeInTheDocument()

    await userEvent.selectOptions(choice, 'Run ticket dispositions')
    expect(await screen.findByRole('row', { name: /Sale/ })).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'New disposition' }))
    const dialog = await screen.findByRole('dialog')
    await userEvent.type(within(dialog).getByLabelText('Name'), 'Skim')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(posted).toEqual([{ name: 'Skim', isActive: true, sortOrder: 0, kind: 11 }]))
  })

  it('shows the flag columns only for statuses and classes', async () => {
    answerLists()
    renderWithProviders(<ListsPage />, setupGranted)

    await screen.findByRole('row', { name: /Shut-in/ })
    expect(screen.getByRole('columnheader', { name: 'In allocation' })).toBeInTheDocument()
    expect(screen.getByRole('columnheader', { name: 'Producing' })).toBeInTheDocument()

    await userEvent.selectOptions(screen.getByLabelText('List'), 'Classes')
    await screen.findByRole('row', { name: /Water injection/ })
    expect(screen.getByRole('columnheader', { name: 'Injection' })).toBeInTheDocument()
    expect(screen.queryByRole('columnheader', { name: 'In allocation' })).not.toBeInTheDocument()

    await userEvent.selectOptions(screen.getByLabelText('List'), 'Routes')
    await screen.findByRole('row', { name: /Route A/ })
    expect(screen.queryByRole('columnheader', { name: 'Producing' })).not.toBeInTheDocument()
    expect(screen.queryByRole('columnheader', { name: 'Code' })).not.toBeInTheDocument()
  })

  it('hides inactive entries until "Show inactive" is ticked', async () => {
    answerLists()
    renderWithProviders(<ListsPage />, setupGranted)

    await screen.findByRole('row', { name: /Shut-in/ })
    expect(screen.queryByRole('row', { name: /Retired status/ })).not.toBeInTheDocument()

    await userEvent.click(screen.getByLabelText('Show inactive'))
    expect(within(screen.getByRole('row', { name: /Retired status/ })).getByText('Inactive')).toBeInTheDocument()
  })

  it('saves a new route to the route list and a status with its flags', async () => {
    answerLists()
    const posts: { path: string; body: unknown }[] = []
    server.use(
      http.post('*/api/app/lists/:what', async ({ request, params }) => {
        posts.push({ path: String(params.what), body: await request.json() })
        return HttpResponse.json({})
      }),
    )
    renderWithProviders(<ListsPage />, setupGranted)

    await userEvent.click(await screen.findByRole('button', { name: 'New status' }))
    let dialog = await screen.findByRole('dialog')
    await userEvent.type(within(dialog).getByLabelText('Code'), 'DRL')
    await userEvent.type(within(dialog).getByLabelText('Name'), 'Drilling')
    await userEvent.click(within(dialog).getByLabelText('Producing'))
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await screen.findByRole('row', { name: /Shut-in/ })

    await userEvent.selectOptions(screen.getByLabelText('List'), 'Routes')
    await userEvent.click(await screen.findByRole('button', { name: 'New route' }))
    dialog = await screen.findByRole('dialog')
    expect(within(dialog).queryByLabelText('Code')).not.toBeInTheDocument()
    await userEvent.type(within(dialog).getByLabelText('Name'), 'Route C')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await screen.findByRole('row', { name: /Route A/ })

    expect(posts).toEqual([
      {
        path: 'status',
        body: { name: 'Drilling', isActive: true, sortOrder: 0, code: 'DRL', isProducing: true, includeInAllocation: false, injectionReportingRequired: false },
      },
      { path: 'item', body: { name: 'Route C', isActive: true, sortOrder: 0, kind: 6 } },
    ])
  })

  it('offers the five new lists', async () => {
    answerLists()
    renderWithProviders(<ListsPage />, setupGranted)
    const choice = await screen.findByLabelText('List')

    await userEvent.selectOptions(choice, 'Formations')
    expect(await screen.findByRole('row', { name: /San Andres/ })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'New formation' })).toBeInTheDocument()

    await userEvent.selectOptions(choice, 'String types')
    expect(await screen.findByRole('row', { name: /Production liner/ })).toBeInTheDocument()

    await userEvent.selectOptions(choice, 'Component types')
    expect(await screen.findByRole('row', { name: /Float shoe/ })).toBeInTheDocument()

    await userEvent.selectOptions(choice, 'Plug types')
    expect(await screen.findByRole('row', { name: /Cast iron bridge plug/ })).toBeInTheDocument()
    expect(screen.queryByRole('columnheader', { name: 'Kind' })).not.toBeInTheDocument()

    await userEvent.selectOptions(choice, 'Cement top methods')
    expect(await screen.findByRole('row', { name: /Cement bond log/ })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'New cement top method' })).toBeInTheDocument()
  })

  it('shows kind for string types and kind and main pipe for component types', async () => {
    answerLists()
    renderWithProviders(<ListsPage />, setupGranted)
    const choice = await screen.findByLabelText('List')

    await userEvent.selectOptions(choice, 'String types')
    const liner = await screen.findByRole('row', { name: /Production liner/ })
    expect(within(liner).getByText('LINER')).toBeInTheDocument()
    expect(within(liner).getByText('Liner')).toBeInTheDocument()
    expect(screen.getByRole('columnheader', { name: 'Kind' })).toBeInTheDocument()
    expect(screen.queryByRole('columnheader', { name: 'Main pipe' })).not.toBeInTheDocument()

    await userEvent.selectOptions(choice, 'Component types')
    const pipe = await screen.findByRole('row', { name: /^Casing/ })
    expect(within(pipe).getAllByText('Casing')).toHaveLength(2)
    expect(within(pipe).getByText('Yes')).toBeInTheDocument()
    expect(within(screen.getByRole('row', { name: /Packer/ })).queryByText('Yes')).not.toBeInTheDocument()
    expect(screen.getByRole('columnheader', { name: 'Main pipe' })).toBeInTheDocument()
    expect(screen.queryByRole('columnheader', { name: 'Code' })).not.toBeInTheDocument()
  })

  it('filters component types by kind', async () => {
    answerLists()
    renderWithProviders(<ListsPage />, setupGranted)

    expect(screen.queryByLabelText('Kind')).not.toBeInTheDocument()
    await userEvent.selectOptions(await screen.findByLabelText('List'), 'Component types')
    await screen.findByRole('row', { name: /Float shoe/ })
    expect(screen.getAllByRole('row')).toHaveLength(7)

    const kind = screen.getByLabelText('Kind')
    expect(within(kind).getAllByRole('option').map((x) => x.textContent)).toEqual(['All kinds', 'Casing', 'Tubing', 'Rods'])
    await userEvent.selectOptions(kind, 'Rods')
    expect(screen.getAllByRole('row')).toHaveLength(3)
    expect(screen.getByRole('row', { name: /Insert pump/ })).toBeInTheDocument()
    expect(screen.queryByRole('row', { name: /Float shoe/ })).not.toBeInTheDocument()
  })

  it('saves a component type with its kind and main-pipe flag', async () => {
    answerLists()
    const posts: { path: string; body: unknown }[] = []
    server.use(
      http.post('*/api/app/lists/:what', async ({ request, params }) => {
        posts.push({ path: String(params.what), body: await request.json() })
        return HttpResponse.json({})
      }),
      http.put('*/api/app/lists/:id/:what', async ({ request, params }) => {
        posts.push({ path: `${String(params.id)}/${String(params.what)}`, body: await request.json() })
        return HttpResponse.json({})
      }),
    )
    renderWithProviders(<ListsPage />, setupGranted)

    await userEvent.selectOptions(await screen.findByLabelText('List'), 'Component types')
    await userEvent.click(await screen.findByRole('button', { name: 'New component type' }))
    let dialog = await screen.findByRole('dialog')
    expect(within(dialog).queryByLabelText('Code')).not.toBeInTheDocument()
    expect(within(within(dialog).getByLabelText('Kind')).getAllByRole('option').map((x) => x.textContent)).toEqual([
      'Casing', 'Tubing', 'Rods',
    ])
    await userEvent.type(within(dialog).getByLabelText('Name'), 'Fiberglass rods')
    await userEvent.selectOptions(within(dialog).getByLabelText('Kind'), 'Rods')
    await userEvent.click(within(dialog).getByLabelText('Main pipe or rod'))
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await screen.findByRole('row', { name: /Float shoe/ })

    await userEvent.selectOptions(screen.getByLabelText('List'), 'String types')
    await userEvent.click(await screen.findByRole('button', { name: 'Edit Production liner' }))
    dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByLabelText('Kind')).toHaveValue('2')
    await userEvent.selectOptions(within(dialog).getByLabelText('Kind'), 'Casing')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await screen.findByRole('row', { name: /Surface casing/ })

    await userEvent.selectOptions(screen.getByLabelText('List'), 'Plug types')
    await userEvent.click(await screen.findByRole('button', { name: 'New plug type' }))
    dialog = await screen.findByRole('dialog')
    expect(within(dialog).queryByLabelText('Kind')).not.toBeInTheDocument()
    await userEvent.type(within(dialog).getByLabelText('Name'), 'Sand plug')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await screen.findByRole('row', { name: /Cement plug/ })

    expect(posts).toEqual([
      { path: 'component-type', body: { name: 'Fiberglass rods', isActive: true, sortOrder: 0, kind: 4, isMainPipe: true, symbol: 0 } },
      { path: 'sty-liner/string-type', body: { name: 'Production liner', isActive: true, sortOrder: 50, code: 'LINER', kind: 1 } },
      { path: 'plug-type', body: { name: 'Sand plug', isActive: true, sortOrder: 0, symbol: 0 } },
    ])
  })

  it('shows and saves "Drawn as" for component types and plug types', async () => {
    answerLists()
    const sent: { path: string; body: unknown }[] = []
    server.use(
      http.post('*/api/app/lists/:what', async ({ request, params }) => {
        sent.push({ path: String(params.what), body: await request.json() })
        return HttpResponse.json({})
      }),
      http.put('*/api/app/lists/:id/:what', async ({ request, params }) => {
        sent.push({ path: `${String(params.id)}/${String(params.what)}`, body: await request.json() })
        return HttpResponse.json({})
      }),
    )
    renderWithProviders(<ListsPage />, setupGranted)
    const choice = await screen.findByLabelText('List')

    await userEvent.selectOptions(choice, 'String types')
    await screen.findByRole('row', { name: /Production liner/ })
    expect(screen.queryByRole('columnheader', { name: 'Drawn as' })).not.toBeInTheDocument()

    await userEvent.selectOptions(choice, 'Component types')
    const packer = await screen.findByRole('row', { name: /^Packer/ })
    expect(screen.getByRole('columnheader', { name: 'Drawn as' })).toBeInTheDocument()
    expect(within(packer).getAllByRole('cell')[3]).toHaveTextContent('Packer')
    expect(within(screen.getByRole('row', { name: /Float shoe/ })).getAllByRole('cell')[3]).toHaveTextContent('Shoe')

    await userEvent.click(screen.getByRole('button', { name: 'Edit Packer' }))
    let dialog = await screen.findByRole('dialog')
    const drawnAs = within(dialog).getByLabelText('Drawn as')
    expect(drawnAs).toHaveValue('5')
    expect(within(drawnAs).getAllByRole('option')).toHaveLength(15)
    await userEvent.selectOptions(drawnAs, 'Anchor')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())

    await userEvent.selectOptions(screen.getByLabelText('List'), 'Plug types')
    const bridge = await screen.findByRole('row', { name: /Cast iron bridge plug/ })
    expect(within(bridge).getAllByRole('cell')[1]).toHaveTextContent('Bridge plug')
    await userEvent.click(screen.getByRole('button', { name: 'New plug type' }))
    dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByLabelText('Drawn as')).toHaveValue('0')
    expect(within(within(dialog).getByLabelText('Drawn as')).getAllByRole('option').map((x) => x.textContent)).toEqual([
      'Plain box', 'Cement plug', 'Bridge plug', 'Cement retainer', 'Packer', 'Fish or junk', 'Fill or sand',
    ])
    await userEvent.type(within(dialog).getByLabelText('Name'), 'Lost tools')
    await userEvent.selectOptions(within(dialog).getByLabelText('Drawn as'), 'Fish or junk')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(sent).toHaveLength(2))

    expect(sent).toEqual([
      { path: 'ct-packer/component-type', body: { name: 'Packer', isActive: true, sortOrder: 40, kind: 3, isMainPipe: false, symbol: 6 } },
      { path: 'plug-type', body: { name: 'Lost tools', isActive: true, sortOrder: 0, symbol: 5 } },
    ])

    await userEvent.selectOptions(screen.getByLabelText('List'), 'Cement top methods')
    await userEvent.click(await screen.findByRole('button', { name: 'New cement top method' }))
    expect(within(await screen.findByRole('dialog')).queryByLabelText('Drawn as')).not.toBeInTheDocument()
  })
})
