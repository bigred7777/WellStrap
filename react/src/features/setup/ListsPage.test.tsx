import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { ListsPage } from './ListsPage'
import { answerLists, setupGranted } from './testData'

describe('ListsPage', () => {
  it('switches between the fifteen lists', async () => {
    answerLists()
    renderWithProviders(<ListsPage />, setupGranted)

    expect(await screen.findByRole('row', { name: /Shut-in/ })).toBeInTheDocument()
    const choice = screen.getByLabelText('List')
    expect(within(choice).getAllByRole('option').map((x) => x.textContent)).toEqual([
      'Statuses', 'Classes', 'Lift types', 'Fields', 'Area offices', 'Superintendents', 'Foremen', 'Engineers', 'Routes', 'Well groups',
      'Formations', 'String types', 'Component types', 'Plug types', 'Cement top methods',
    ])

    await userEvent.selectOptions(choice, 'Foremen')
    expect(await screen.findByRole('row', { name: /Dana Ortiz/ })).toBeInTheDocument()
    expect(screen.queryByRole('row', { name: /Shut-in/ })).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'New foreman' })).toBeInTheDocument()

    await userEvent.selectOptions(choice, 'Lift types')
    expect(await screen.findByRole('row', { name: /Rod pump/ })).toBeInTheDocument()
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
      { path: 'component-type', body: { name: 'Fiberglass rods', isActive: true, sortOrder: 0, kind: 4, isMainPipe: true } },
      { path: 'sty-liner/string-type', body: { name: 'Production liner', isActive: true, sortOrder: 50, code: 'LINER', kind: 1 } },
      { path: 'plug-type', body: { name: 'Sand plug', isActive: true, sortOrder: 0 } },
    ])
  })
})
