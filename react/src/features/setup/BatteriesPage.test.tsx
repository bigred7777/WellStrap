import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { BatteriesPage } from './BatteriesPage'
import { answerLists, battery, operator, setupGranted } from './testData'

describe('BatteriesPage', () => {
  it('adds a battery and marks one inactive', async () => {
    // The first battery has a permit already, which an edit of something else keeps.
    let list = [battery(1, { comminglePermit: 'P-9' })]
    const posted: unknown[] = []
    const put: unknown[] = []
    answerLists()
    server.use(
      http.get('*/api/app/operators', () => HttpResponse.json({ items: [operator(1)] })),
      http.get('*/api/app/batteries', () => HttpResponse.json({ items: list })),
      http.post('*/api/app/batteries', async ({ request }) => {
        const body = (await request.json()) as { name: string }
        posted.push(body)
        list = [...list, battery(2, { name: body.name })]
        return HttpResponse.json(list[1])
      }),
      http.put('*/api/app/batteries/bat-1', async ({ request }) => {
        const body = (await request.json()) as { isActive: boolean }
        put.push(body)
        list = list.map((x) => (x.id === 'bat-1' ? { ...x, isActive: body.isActive } : x))
        return HttpResponse.json(list[0])
      }),
    )
    renderWithProviders(<BatteriesPage />, setupGranted)

    await userEvent.click(await screen.findByRole('button', { name: 'New battery' }))
    let dialog = await screen.findByRole('dialog')
    await userEvent.selectOptions(within(dialog).getByLabelText('Operator'), 'Operator 1')
    await userEvent.type(within(dialog).getByLabelText('Name'), 'Bluff North')
    await userEvent.selectOptions(within(dialog).getByLabelText('Route'), 'Route B')
    await userEvent.type(within(dialog).getByLabelText('Latitude'), '32.5')
    await userEvent.type(within(dialog).getByLabelText('Longitude'), '-103.25')
    await userEvent.type(within(dialog).getByLabelText('Commingle permit'), ' 00417 ')
    await userEvent.type(within(dialog).getByLabelText('Comments'), ' Gate code at the office ')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    expect(await screen.findByRole('row', { name: /Bluff North/ })).toBeInTheDocument()
    expect(posted).toEqual([
      { operatorId: 'op-1', name: 'Bluff North', isActive: true, routeId: 'item-6-2', latitude: 32.5, longitude: -103.25, comminglePermit: '00417', comments: 'Gate code at the office' },
    ])

    await userEvent.click(screen.getByRole('button', { name: 'Edit Battery 1' }))
    dialog = await screen.findByRole('dialog')
    await userEvent.click(within(dialog).getByLabelText('Active'))
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))

    // Inactive batteries drop out of the list until asked for.
    await screen.findByRole('row', { name: /Bluff North/ })
    expect(screen.queryByRole('row', { name: /Battery 1/ })).not.toBeInTheDocument()
    expect(put).toEqual([{ operatorId: 'op-1', name: 'Battery 1', isActive: false, routeId: null, latitude: null, longitude: null, comminglePermit: 'P-9', comments: null }])

    // The name opens the battery's tanks and meters.
    expect(screen.getByRole('link', { name: 'Bluff North' })).toHaveAttribute('href', '/setup/batteries/bat-2')

    await userEvent.click(screen.getByLabelText('Show inactive'))
    expect(within(screen.getByRole('row', { name: /Battery 1/ })).getByText('Inactive')).toBeInTheDocument()
  })
})
