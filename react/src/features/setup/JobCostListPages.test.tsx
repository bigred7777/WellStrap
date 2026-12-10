import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { ExpenseItemsPage } from './ExpenseItemsPage'
import { ServiceCompaniesPage } from './ServiceCompaniesPage'
import { SetupLayout } from './SetupLayout'
import { refusal, setupGranted } from './testData'

const items = [
  { id: 'i-1', name: 'Rig time', code: '8310', isActive: true, sortOrder: 10 },
  { id: 'i-2', name: 'Downhole pump', code: null, isActive: true, sortOrder: 20 },
  { id: 'i-3', name: 'Fishing tools', code: '8372', isActive: false, sortOrder: 30 },
]
const companies = [
  { id: 'c-1', name: 'Llano Well Service', shortName: 'Llano', vendorNumber: 'V-1042', phone: '555-0142', isActive: true },
  { id: 'c-2', name: 'Caprock Pump & Supply', shortName: null, vendorNumber: null, phone: null, isActive: false },
]

describe('ExpenseItemsPage', () => {
  it('lists every item, inactive ones greyed, and adds one after the last', async () => {
    const saved: unknown[] = []
    const asked: string[] = []
    server.use(
      http.get('*/api/app/job-cost-lists/expense-items', ({ request }) => {
        asked.push(new URL(request.url).search)
        return HttpResponse.json({ items })
      }),
      http.post('*/api/app/job-cost-lists/expense-item', async ({ request }) => {
        saved.push(await request.json())
        return HttpResponse.json(items[0])
      }),
    )
    renderWithProviders(<ExpenseItemsPage />, setupGranted)

    const row = await screen.findByRole('row', { name: /Rig time/ })
    expect(within(row).getByText('8310')).toBeInTheDocument()
    expect(asked[0]).toBe('?includeInactive=true')
    expect(screen.getAllByRole('columnheader').map((x) => x.textContent)).toEqual(['Name', 'Code', 'State', 'Actions'])
    const inactive = screen.getByRole('row', { name: /Fishing tools/ })
    expect(inactive).toHaveClass('text-slate-400')
    expect(within(inactive).getByText('Inactive')).toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: 'New expense item' }))
    const dialog = await screen.findByRole('dialog')
    await userEvent.type(within(dialog).getByLabelText('Name'), ' Crane ')
    await userEvent.type(within(dialog).getByLabelText('Code'), ' 8380 ')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))

    await screen.findByRole('row', { name: /Rig time/ })
    expect(saved).toEqual([{ name: 'Crane', code: '8380', isActive: true, sortOrder: 40, drillingClass: null }])
  })

  it('edits one, keeping its place, and shows a duplicate name beside the field', async () => {
    const saved: unknown[] = []
    server.use(
      http.get('*/api/app/job-cost-lists/expense-items', () => HttpResponse.json({ items })),
      http.put('*/api/app/job-cost-lists/i-2/expense-item', async ({ request }) => {
        saved.push(await request.json())
        return refusal('WellStrap:JobCosts:DuplicateName', "There is already an entry named 'Rig time'.")
      }),
    )
    renderWithProviders(<ExpenseItemsPage />, setupGranted)

    await userEvent.click(within(await screen.findByRole('row', { name: /Downhole pump/ })).getByRole('button', { name: 'Edit' }))
    const dialog = await screen.findByRole('dialog')
    const name = within(dialog).getByLabelText('Name')
    await userEvent.clear(name)
    await userEvent.type(name, 'Rig time')
    await userEvent.click(within(dialog).getByLabelText('Active'))
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))

    const alert = await within(dialog).findByRole('alert')
    expect(alert).toHaveTextContent("There is already an entry named 'Rig time'.")
    expect(name.parentElement).toContainElement(alert)
    expect(saved).toEqual([{ name: 'Rig time', code: null, isActive: false, sortOrder: 20, drillingClass: null }])
  })

  it('says why an item used on a cost cannot be deleted', async () => {
    server.use(
      http.get('*/api/app/job-cost-lists/expense-items', () => HttpResponse.json({ items })),
      http.delete('*/api/app/job-cost-lists/i-1/expense-item', () =>
        refusal('WellStrap:JobCosts:InUse', 'This entry is used on a cost and cannot be deleted. Make it inactive instead.'),
      ),
    )
    renderWithProviders(<ExpenseItemsPage />, setupGranted)

    await userEvent.click(await screen.findByRole('button', { name: 'Delete Rig time' }))
    const dialog = await screen.findByRole('dialog')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Delete expense item' }))
    expect(await within(dialog).findByRole('alert')).toHaveTextContent('This entry is used on a cost and cannot be deleted. Make it inactive instead.')
  })
})

describe('ServiceCompaniesPage', () => {
  it('lists companies with their columns and saves a new one', async () => {
    const saved: unknown[] = []
    server.use(
      http.get('*/api/app/job-cost-lists/service-companies', () => HttpResponse.json({ items: companies })),
      http.post('*/api/app/job-cost-lists/service-company', async ({ request }) => {
        saved.push(await request.json())
        return HttpResponse.json(companies[0])
      }),
      http.delete('*/api/app/job-cost-lists/c-1/service-company', () => refusal('WellStrap:JobCosts:InUse', 'This entry is used on a cost and cannot be deleted. Make it inactive instead.')),
    )
    renderWithProviders(<ServiceCompaniesPage />, setupGranted)

    const row = await screen.findByRole('row', { name: /Llano Well Service/ })
    expect(within(row).getAllByRole('cell').slice(0, 4).map((x) => x.textContent)).toEqual(['Llano Well Service', 'Llano', 'V-1042', '555-0142'])
    expect(screen.getAllByRole('columnheader').map((x) => x.textContent)).toEqual(['Name', 'Short name', 'Vendor number', 'Phone', 'State', 'Actions'])
    expect(screen.getByRole('row', { name: /Caprock/ })).toHaveClass('text-slate-400')

    await userEvent.click(screen.getByRole('button', { name: 'New service company' }))
    let dialog = await screen.findByRole('dialog')
    await userEvent.type(within(dialog).getByLabelText('Name'), 'Mesa Hot Oil')
    await userEvent.type(within(dialog).getByLabelText('Phone'), '555-0188')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await screen.findByRole('row', { name: /Llano Well Service/ })
    expect(saved).toEqual([{ name: 'Mesa Hot Oil', shortName: null, vendorNumber: null, phone: '555-0188', isActive: true }])

    await userEvent.click(screen.getByRole('button', { name: 'Delete Llano Well Service' }))
    dialog = await screen.findByRole('dialog')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Delete service company' }))
    expect(await within(dialog).findByRole('alert')).toHaveTextContent('Make it inactive instead.')
  })
})

describe('SetupLayout', () => {
  it('links to both lists', async () => {
    renderWithProviders(<SetupLayout />, setupGranted)
    const nav = await screen.findByRole('navigation', { name: 'Setup' })
    expect(within(nav).getByRole('link', { name: 'Expense items' })).toHaveAttribute('href', '/setup/expense-items')
    expect(within(nav).getByRole('link', { name: 'Service companies' })).toHaveAttribute('href', '/setup/service-companies')
  })
})
