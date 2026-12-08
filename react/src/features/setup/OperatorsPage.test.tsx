import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { OperatorsPage } from './OperatorsPage'
import { operator, refusal, setupGranted } from './testData'

describe('OperatorsPage', () => {
  it('lists operators and adds one through the dialog', async () => {
    const saved: unknown[] = []
    let list = [operator(1)]
    server.use(
      http.get('*/api/app/operators', () => HttpResponse.json({ items: list })),
      http.post('*/api/app/operators', async ({ request }) => {
        const body = (await request.json()) as { name: string }
        saved.push(body)
        list = [...list, operator(2, { name: body.name })]
        return HttpResponse.json(list[1])
      }),
    )
    renderWithProviders(<OperatorsPage />, setupGranted)

    expect(await screen.findByRole('row', { name: /Operator 1/ })).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'New operator' }))
    const dialog = await screen.findByRole('dialog')
    await userEvent.type(within(dialog).getByLabelText('Name'), '  Juniper Basin Oil ')
    await userEvent.type(within(dialog).getByLabelText('Label for its own well ID'), 'Asset no.')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('row', { name: /Juniper Basin Oil/ })).toBeInTheDocument()
    expect(saved).toEqual([
      { name: 'Juniper Basin Oil', isActive: true, leaseIdLabel: null, wellIdLabel: 'Asset no.', auxId1Label: null, auxId2Label: null },
    ])
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  })

  it('shows the duplicate-name message from the server beside the name field', async () => {
    server.use(
      http.get('*/api/app/operators', () => HttpResponse.json({ items: [operator(1)] })),
      http.post('*/api/app/operators', () =>
        refusal('WellStrap:Operators:DuplicateName', "There is already an operator named 'Operator 1'."),
      ),
    )
    renderWithProviders(<OperatorsPage />, setupGranted)

    await userEvent.click(await screen.findByRole('button', { name: 'New operator' }))
    const dialog = await screen.findByRole('dialog')
    const name = within(dialog).getByLabelText('Name')
    await userEvent.type(name, 'Operator 1')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))

    const alert = await within(dialog).findByRole('alert')
    expect(alert).toHaveTextContent("There is already an operator named 'Operator 1'.")
    // Beside the field, not in the general message area at the foot of the form.
    expect(name.parentElement).toContainElement(alert)
    expect(within(dialog).getAllByRole('alert')).toHaveLength(1)
  })

  it('explains why an operator with leases cannot be deleted', async () => {
    server.use(
      http.get('*/api/app/operators', () => HttpResponse.json({ items: [operator(1)] })),
      http.delete('*/api/app/operators/op-1', () =>
        refusal('WellStrap:Operators:HasLeasesOrBatteries', 'This operator has leases or batteries and cannot be deleted.'),
      ),
    )
    renderWithProviders(<OperatorsPage />, setupGranted)

    await userEvent.click(await screen.findByRole('button', { name: 'Delete Operator 1' }))
    const dialog = await screen.findByRole('dialog')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Delete operator' }))

    expect(await within(dialog).findByRole('alert')).toHaveTextContent(
      'This operator has leases or batteries and cannot be deleted.',
    )
    // The page behind the dialog is hidden from assistive technology while it is open.
    expect(screen.getByRole('row', { name: /Operator 1/, hidden: true })).toBeInTheDocument()
  })
})
