import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { DispositionCodesPage } from './DispositionCodesPage'
import { SetupLayout } from './SetupLayout'
import { dispositionCodes } from './dispositionCodes.testData'
import { refusal, setupGranted } from './testData'

function answerCodes() {
  server.use(http.get('*/api/app/disposition-codes', () => HttpResponse.json({ items: dispositionCodes })))
}

const closed = () => waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())

describe('DispositionCodesPage', () => {
  it('lists oil and gas codes in a table each, with the one that takes direct entry marked', async () => {
    answerCodes()
    renderWithProviders(<DispositionCodesPage />, setupGranted)

    const oil = await screen.findByRole('table', { name: 'Oil' })
    const gas = screen.getByRole('table', { name: 'Gas' })
    expect(within(oil).getAllByRole('columnheader').map((x) => x.textContent)).toEqual(['Code', 'Name', 'State', 'Actions'])
    expect(within(oil).getAllByRole('row').slice(1).map((row) => within(row).getAllByRole('cell').slice(0, 3).map((x) => x.textContent))).toEqual([
      ['0', 'Pipeline', 'Active'],
      ['1', 'TruckDirect entry', 'Active'],
      ['8', 'Skim', 'Inactive'],
    ])
    expect(within(gas).getAllByRole('row').slice(1).map((row) => within(row).getAllByRole('cell')[1].textContent)).toEqual(['Transmission line', 'Processing plantDirect entry'])
    expect(within(oil).getByRole('row', { name: /Skim/ })).toHaveClass('text-slate-400')

    // One a meter type or a ticket disposition has can be made inactive, not deleted.
    expect(screen.queryByRole('button', { name: 'Delete oil code 1 Truck' })).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Delete oil code 0 Pipeline' })).toBeInTheDocument()
  })

  it('adds a code for a product, after the last, and says whom the direct-entry mark is taken from', async () => {
    answerCodes()
    const saved: unknown[] = []
    server.use(
      http.post('*/api/app/disposition-codes', async ({ request }) => {
        saved.push(await request.json())
        return HttpResponse.json(dispositionCodes[0])
      }),
    )
    renderWithProviders(<DispositionCodesPage />, setupGranted)
    await screen.findByRole('table', { name: 'Oil' })

    await userEvent.click(screen.getByRole('button', { name: 'New code' }))
    const dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByLabelText('Product')).toHaveValue('1')
    const mark = within(dialog).getByLabelText('Direct-entry oil goes to this code')
    expect(within(dialog).queryByText(/takes it from/)).not.toBeInTheDocument()
    await userEvent.click(mark)
    expect(within(dialog).getByText('Truck has it now. Choosing it here takes it from Truck.')).toBeInTheDocument()

    await userEvent.selectOptions(within(dialog).getByLabelText('Product'), 'Gas')
    expect(within(dialog).getByLabelText('Direct-entry gas goes to this code')).toBeChecked()
    expect(within(dialog).getByText('Processing plant has it now. Choosing it here takes it from Processing plant.')).toBeInTheDocument()
    await userEvent.type(within(dialog).getByLabelText('Code'), ' 12 ')
    await userEvent.type(within(dialog).getByLabelText('Name'), ' Sold at wellhead ')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await closed()
    expect(saved).toEqual([{ product: 2, code: '12', name: 'Sold at wellhead', isActive: true, sortOrder: 60, takesDirectEntry: true }])
  })

  it('edits a code without offering its product, and shows a duplicate beside Code', async () => {
    answerCodes()
    const saved: unknown[] = []
    server.use(
      http.put('*/api/app/disposition-codes/oil-0', async ({ request }) => {
        saved.push(await request.json())
        return refusal('WellStrap:Regulatory:DuplicateCode', 'There is already a code 1 for that product.')
      }),
    )
    renderWithProviders(<DispositionCodesPage />, setupGranted)

    await userEvent.click(within(await screen.findByRole('row', { name: /Pipeline/ })).getByRole('button', { name: 'Edit' }))
    const dialog = await screen.findByRole('dialog', { name: 'Edit oil code 0 Pipeline' })
    expect(within(dialog).queryByLabelText('Product')).not.toBeInTheDocument()
    const code = within(dialog).getByLabelText('Code')
    await userEvent.clear(code)
    await userEvent.type(code, '1')
    await userEvent.click(within(dialog).getByLabelText('Active'))
    // An inactive code cannot take direct entry.
    expect(within(dialog).getByLabelText('Direct-entry oil goes to this code')).toBeDisabled()
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))

    const message = await within(dialog).findByText('There is already a code 1 for that product.')
    expect(code.parentElement).toContainElement(message)
    expect(saved).toEqual([{ product: 1, code: '1', name: 'Pipeline', isActive: false, sortOrder: 10, takesDirectEntry: false }])
  })

  it('deletes a code after asking, and shows a refusal in the question', async () => {
    answerCodes()
    let deleted = 0
    server.use(
      http.delete('*/api/app/disposition-codes/oil-0', () => {
        deleted += 1
        return deleted === 1 ? refusal('WellStrap:Regulatory:CodeInUse', 'A meter type or a run ticket disposition has this code.') : new HttpResponse(null, { status: 204 })
      }),
    )
    renderWithProviders(<DispositionCodesPage />, setupGranted)

    await userEvent.click(await screen.findByRole('button', { name: 'Delete oil code 0 Pipeline' }))
    const dialog = await screen.findByRole('dialog', { name: 'Delete oil code 0 Pipeline?' })
    await userEvent.click(within(dialog).getByRole('button', { name: 'Delete code' }))
    expect(await within(dialog).findByText('A meter type or a run ticket disposition has this code.')).toBeInTheDocument()
    await userEvent.click(within(dialog).getByRole('button', { name: 'Delete code' }))
    await closed()
    expect(deleted).toBe(2)
  })

  it('is reached from the setup links', async () => {
    answerCodes()
    renderWithProviders(<SetupLayout />, { ...setupGranted, route: '/setup/operators' })
    expect(await screen.findByRole('link', { name: 'Disposition codes' })).toHaveAttribute('href', '/setup/disposition-codes')
  })
})
