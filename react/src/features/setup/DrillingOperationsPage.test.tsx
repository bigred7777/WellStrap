import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { DrillingOperationsPage } from './DrillingOperationsPage'
import { ExpenseItemsPage } from './ExpenseItemsPage'
import { SetupLayout } from './SetupLayout'
import { refusal, setupGranted } from './testData'

const operations = [
  { id: 'op-1', name: 'Rig up and rig down', code: '01', isActive: true, sortOrder: 10, inUse: false },
  { id: 'op-2', name: 'Drilling', code: '02', isActive: true, sortOrder: 20, inUse: true },
  { id: 'op-3', name: 'Coring', code: null, isActive: false, sortOrder: 160, inUse: false },
]

describe('DrillingOperationsPage', () => {
  it('lists the operations, inactive ones greyed, and adds one after the last', async () => {
    const saved: unknown[] = []
    server.use(
      http.get('*/api/app/drilling-operations', () => HttpResponse.json({ items: operations })),
      http.post('*/api/app/drilling-operations', async ({ request }) => {
        saved.push(await request.json())
        return HttpResponse.json(operations[0])
      }),
    )
    renderWithProviders(<DrillingOperationsPage />, setupGranted)

    const row = await screen.findByRole('row', { name: /Rig up and rig down/ })
    expect(screen.getAllByRole('columnheader').map((x) => x.textContent)).toEqual(['Name', 'Code', 'State', 'Actions'])
    expect(within(row).getAllByRole('cell').slice(0, 3).map((x) => x.textContent)).toEqual(['Rig up and rig down', '01', 'Active'])
    expect(screen.getByRole('row', { name: /Coring/ })).toHaveClass('text-slate-400')
    // One on a time log can be made inactive, not deleted.
    expect(screen.queryByRole('button', { name: 'Delete Drilling' })).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Delete Coring' })).toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: 'New operation' }))
    const dialog = await screen.findByRole('dialog')
    await userEvent.type(within(dialog).getByLabelText('Name'), ' Milling ')
    await userEvent.type(within(dialog).getByLabelText('Code'), '30')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))

    await screen.findByRole('row', { name: /Rig up and rig down/ })
    expect(saved).toEqual([{ name: 'Milling', code: '30', isActive: true, sortOrder: 170 }])
  })

  it('edits one, keeping its place, and shows a duplicate name beside the field', async () => {
    const saved: unknown[] = []
    server.use(
      http.get('*/api/app/drilling-operations', () => HttpResponse.json({ items: operations })),
      http.put('*/api/app/drilling-operations/op-2', async ({ request }) => {
        saved.push(await request.json())
        return refusal('WellStrap:Drilling:DuplicateOperationName', "There is already an operation named 'Coring'.")
      }),
    )
    renderWithProviders(<DrillingOperationsPage />, setupGranted)

    await userEvent.click(within(await screen.findByRole('row', { name: /^Drilling/ })).getByRole('button', { name: 'Edit' }))
    const dialog = await screen.findByRole('dialog')
    const name = within(dialog).getByLabelText('Name')
    await userEvent.clear(name)
    await userEvent.type(name, 'Coring')
    await userEvent.click(within(dialog).getByLabelText('Active'))
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))

    expect(await within(dialog).findByText("There is already an operation named 'Coring'.")).toBeInTheDocument()
    expect(saved).toEqual([{ name: 'Coring', code: '02', isActive: false, sortOrder: 20 }])
  })

  it('deletes one that is not in use', async () => {
    const deleted: string[] = []
    server.use(
      http.get('*/api/app/drilling-operations', () => HttpResponse.json({ items: operations })),
      http.delete('*/api/app/drilling-operations/:id', ({ params }) => {
        deleted.push(String(params.id))
        return new HttpResponse(null, { status: 204 })
      }),
    )
    renderWithProviders(<DrillingOperationsPage />, setupGranted)

    await userEvent.click(await screen.findByRole('button', { name: 'Delete Coring' }))
    await userEvent.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Delete operation' }))
    await screen.findByRole('row', { name: /Rig up and rig down/ })
    expect(deleted).toEqual(['op-3'])
  })

  it('is linked from Setup', async () => {
    renderWithProviders(<SetupLayout />, { ...setupGranted, route: '/setup/drilling-operations' })
    const nav = await screen.findByRole('navigation', { name: 'Setup' })
    expect(within(nav).getByRole('link', { name: 'Drilling operations' })).toHaveAttribute('href', '/setup/drilling-operations')
  })
})

describe('An expense item\'s drilling class', () => {
  const items = [
    { id: 'i-1', name: 'Casing', code: '9210', isActive: true, sortOrder: 10, drillingClass: 2 },
    { id: 'i-2', name: 'Rig time', code: '8310', isActive: true, sortOrder: 20, drillingClass: null },
  ]

  it('is shown in the dialog and saved, or set back to none', async () => {
    const saved: unknown[] = []
    server.use(
      http.get('*/api/app/job-cost-lists/expense-items', () => HttpResponse.json({ items })),
      http.put('*/api/app/job-cost-lists/:id/expense-item', async ({ request }) => {
        saved.push(await request.json())
        return HttpResponse.json(items[0])
      }),
    )
    renderWithProviders(<ExpenseItemsPage />, setupGranted)

    await userEvent.click(within(await screen.findByRole('row', { name: /Rig time/ })).getByRole('button', { name: 'Edit' }))
    let dialog = await screen.findByRole('dialog')
    const picker = within(dialog).getByLabelText('Drilling class')
    expect(picker).toHaveValue('')
    expect(within(picker).getAllByRole('option').map((x) => x.textContent)).toEqual(['None', 'Intangible drilling', 'Tangible drilling', 'Intangible completion', 'Tangible completion'])
    await userEvent.selectOptions(picker, 'Intangible drilling')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await screen.findByRole('row', { name: /Rig time/ })
    expect(saved[0]).toEqual({ name: 'Rig time', code: '8310', isActive: true, sortOrder: 20, drillingClass: 1 })

    await userEvent.click(within(screen.getByRole('row', { name: /Casing/ })).getByRole('button', { name: 'Edit' }))
    dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByLabelText('Drilling class')).toHaveValue('2')
    await userEvent.selectOptions(within(dialog).getByLabelText('Drilling class'), 'None')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await screen.findByRole('row', { name: /Rig time/ })
    expect(saved[1]).toEqual({ name: 'Casing', code: '9210', isActive: true, sortOrder: 10, drillingClass: null })
  })
})
