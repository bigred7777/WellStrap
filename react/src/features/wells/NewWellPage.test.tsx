import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { refusal } from '@/features/setup/testData'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { todayIso } from './format'
import { NewWellPage } from './NewWellPage'
import { answerFormData, canEdit, overview } from './testData'

async function fillRequired() {
  await screen.findByRole('option', { name: 'Arroyo State (Operator 1)' })
  await userEvent.selectOptions(screen.getByLabelText('Lease'), 'lease-1')
  await userEvent.type(screen.getByLabelText('Well number'), '14H')
  await screen.findByRole('option', { name: 'Active' })
  await userEvent.selectOptions(screen.getByLabelText('Status'), 'st-a')
}

describe('NewWellPage', () => {
  it('requires lease, well number, status and effective date', async () => {
    answerFormData()
    renderWithProviders(<NewWellPage />, canEdit)

    await screen.findByRole('option', { name: 'Active' })
    for (const label of ['Lease', 'Well number', 'Status', 'Effective date']) {
      expect(screen.getByLabelText(label)).toBeRequired()
    }
    for (const label of ['API number', 'Class', 'Battery', 'Total depth (ft)', 'Completion name']) {
      expect(screen.getByLabelText(label)).not.toBeRequired()
    }
  })

  it("accepts an API number with dashes and shows the server's duplicate message beside that field", async () => {
    answerFormData()
    const posted: { apiNumber: string }[] = []
    server.use(
      http.post('*/api/app/wells', async ({ request }) => {
        posted.push((await request.json()) as { apiNumber: string })
        return refusal('WellStrap:Wells:DuplicateApiNumber', 'Another well already has API number 3001591234.')
      }),
    )
    renderWithProviders(<NewWellPage />, canEdit)

    await fillRequired()
    const api = screen.getByLabelText('API number')
    await userEvent.type(api, '30-015-91234')
    await userEvent.click(screen.getByRole('button', { name: 'Create well' }))

    const alert = await screen.findByRole('alert')
    expect(alert).toHaveTextContent('Another well already has API number 3001591234.')
    expect(api.parentElement).toContainElement(alert)
    expect(screen.getAllByRole('alert')).toHaveLength(1)
    // Sent as typed; the server strips the punctuation.
    expect(posted[0].apiNumber).toBe('30-015-91234')
  })

  it('tells a limited user when the well would be outside their access', async () => {
    answerFormData()
    const sentence = 'You can only add wells inside your own access. Choose a route, battery, foreman, superintendent or lease that is assigned to you.'
    server.use(http.post('*/api/app/wells', () => refusal('WellStrap:Access:OutsideYourAccess', sentence)))
    renderWithProviders(<NewWellPage />, canEdit)

    await fillRequired()
    await userEvent.click(screen.getByRole('button', { name: 'Create well' }))
    expect(await screen.findByRole('alert')).toHaveTextContent(sentence)
    // Still on the form, with what was typed.
    expect(screen.getByLabelText('Well number')).toHaveValue('14H')
  })

  it('defaults the effective date to today and refuses a later one', async () => {
    answerFormData()
    renderWithProviders(<NewWellPage />, canEdit)

    const date = await screen.findByLabelText('Effective date')
    expect(date).toHaveValue(todayIso())
    expect(date).toHaveAttribute('max', todayIso())
  })

  it('offers only active list entries', async () => {
    answerFormData()
    renderWithProviders(<NewWellPage />, canEdit)

    await screen.findByRole('option', { name: 'Dana Ortiz' })
    expect(screen.queryByRole('option', { name: /Gone Foreman/ })).not.toBeInTheDocument()
    expect(screen.queryByRole('option', { name: /Retired status/ })).not.toBeInTheDocument()
    expect(screen.getByRole('option', { name: 'Battery 1' })).toBeInTheDocument()
    expect(screen.queryByRole('option', { name: /Battery 2/ })).not.toBeInTheDocument()
  })

  it("opens the new well's overview after saving", async () => {
    answerFormData()
    const posted: unknown[] = []
    server.use(
      http.post('*/api/app/wells', async ({ request }) => {
        posted.push(await request.json())
        return HttpResponse.json(overview({ id: 'well-new' }))
      }),
    )
    const { router } = renderWithProviders(<NewWellPage />, canEdit)

    await fillRequired()
    await userEvent.type(screen.getByLabelText('State'), 'nm')
    await userEvent.type(screen.getByLabelText('Total depth (ft)'), '9000')
    await userEvent.selectOptions(screen.getByLabelText('Foreman'), 'item-4-1')
    await userEvent.click(screen.getByRole('button', { name: 'Create well' }))

    await waitFor(() => expect(router.state.location.pathname).toBe('/wells/well-new'))
    expect(posted[0]).toMatchObject({
      leaseId: 'lease-1',
      wellNumber: '14H',
      state: 'NM',
      apiNumber: null,
      wellbore: { totalDepth: 9000, plugBackDepth: null, isHorizontal: false },
      completion: { name: null, fieldId: null },
      assignment: { effectiveDate: todayIso(), statusId: 'st-a', foremanId: 'item-4-1', classId: null, routeId: null },
    })
  })
})
