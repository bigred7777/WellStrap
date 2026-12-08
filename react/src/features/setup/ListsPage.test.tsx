import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { ListsPage } from './ListsPage'
import { answerLists, setupGranted } from './testData'

describe('ListsPage', () => {
  it('switches between the ten lists', async () => {
    answerLists()
    renderWithProviders(<ListsPage />, setupGranted)

    expect(await screen.findByRole('row', { name: /Shut-in/ })).toBeInTheDocument()
    const choice = screen.getByLabelText('List')
    expect(within(choice).getAllByRole('option').map((x) => x.textContent)).toEqual([
      'Statuses', 'Classes', 'Lift types', 'Fields', 'Area offices', 'Superintendents', 'Foremen', 'Engineers', 'Routes', 'Well groups',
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
})
