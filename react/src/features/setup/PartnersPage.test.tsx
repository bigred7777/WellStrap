import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { PartnersPage } from './PartnersPage'
import { SetupLayout } from './SetupLayout'
import { refusal, setupGranted } from './testData'

const partners = [
  { id: 'p-1', name: 'Dry Fork Partners LP', contact: 'R. Alvarez', phone: '555-0131', email: 'ralvarez@dryfork.example', address: 'PO Box 12\nMidland', notes: null, isActive: true, wellCount: 41 },
  { id: 'p-2', name: 'Sandhill Royalty Trust', contact: null, phone: '555-0119', email: null, address: null, notes: null, isActive: false, wellCount: 6 },
]

describe('PartnersPage', () => {
  it('lists every partner with its wells, inactive ones greyed, and saves a new one', async () => {
    const saved: unknown[] = []
    const asked: string[] = []
    server.use(
      http.get('*/api/app/partners', ({ request }) => {
        asked.push(new URL(request.url).search)
        return HttpResponse.json({ items: partners })
      }),
      http.post('*/api/app/partners', async ({ request }) => {
        saved.push(await request.json())
        return HttpResponse.json(partners[0])
      }),
    )
    renderWithProviders(<PartnersPage />, setupGranted)

    const row = await screen.findByRole('row', { name: /Dry Fork/ })
    expect(asked[0]).toBe('?includeInactive=true')
    expect(screen.getAllByRole('columnheader').map((x) => x.textContent)).toEqual(['Name', 'Contact', 'Phone', 'Email', 'Wells', 'State', 'Actions'])
    expect(within(row).getAllByRole('cell').slice(0, 6).map((x) => x.textContent)).toEqual(['Dry Fork Partners LP', 'R. Alvarez', '555-0131', 'ralvarez@dryfork.example', '41', 'Active'])
    expect(screen.getByRole('row', { name: /Sandhill/ })).toHaveClass('text-slate-400')

    await userEvent.click(screen.getByRole('button', { name: 'New partner' }))
    const dialog = await screen.findByRole('dialog')
    await userEvent.type(within(dialog).getByLabelText('Name'), ' Llano Estacado Minerals ')
    await userEvent.type(within(dialog).getByLabelText('Contact'), 'J. Whitfield')
    await userEvent.type(within(dialog).getByLabelText('Address'), 'PO Box 4{enter}Lubbock')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await screen.findByRole('row', { name: /Dry Fork/ })
    expect(saved).toEqual([{ name: 'Llano Estacado Minerals', contact: 'J. Whitfield', phone: null, email: null, address: 'PO Box 4\nLubbock', notes: null, isActive: true }])
  })

  it('edits one, shows a duplicate name beside the field, and says why one in a well cannot be deleted', async () => {
    const saved: unknown[] = []
    server.use(
      http.get('*/api/app/partners', () => HttpResponse.json({ items: partners })),
      http.put('*/api/app/partners/p-1', async ({ request }) => {
        saved.push(await request.json())
        return refusal('WellStrap:Partners:DuplicateName', "There is already a partner named 'Sandhill Royalty Trust'.")
      }),
      http.delete('*/api/app/partners/p-1', () => refusal('WellStrap:Partners:InUse', 'This partner is in a well and cannot be deleted. Make it inactive instead.')),
    )
    renderWithProviders(<PartnersPage />, setupGranted)

    await userEvent.click(within(await screen.findByRole('row', { name: /Dry Fork/ })).getByRole('button', { name: 'Edit' }))
    let dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByLabelText('Address')).toHaveValue('PO Box 12\nMidland')
    const name = within(dialog).getByLabelText('Name')
    await userEvent.clear(name)
    await userEvent.type(name, 'Sandhill Royalty Trust')
    await userEvent.click(within(dialog).getByLabelText('Active'))
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    const alert = await within(dialog).findByRole('alert')
    expect(alert).toHaveTextContent("There is already a partner named 'Sandhill Royalty Trust'.")
    expect(name.parentElement).toContainElement(alert)
    expect(saved[0]).toMatchObject({ name: 'Sandhill Royalty Trust', contact: 'R. Alvarez', isActive: false })
    await userEvent.click(within(dialog).getByRole('button', { name: 'Cancel' }))

    await userEvent.click(screen.getByRole('button', { name: 'Delete Dry Fork Partners LP' }))
    dialog = await screen.findByRole('dialog')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Delete partner' }))
    expect(await within(dialog).findByRole('alert')).toHaveTextContent('Make it inactive instead.')
  })

  it('is linked from Setup', async () => {
    renderWithProviders(<SetupLayout />, setupGranted)
    expect(within(await screen.findByRole('navigation', { name: 'Setup' })).getByRole('link', { name: 'Partners' })).toHaveAttribute('href', '/setup/partners')
  })
})
