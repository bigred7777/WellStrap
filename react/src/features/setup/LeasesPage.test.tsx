import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { LeasesPage } from './LeasesPage'
import { lease, operator, setupGranted } from './testData'

function answer() {
  const requests: (string | null)[] = []
  const all = [lease(1, { wellCount: 14 }), lease(2, { operatorId: 'op-2', operatorName: 'Operator 2' })]
  server.use(
    http.get('*/api/app/operators', () => HttpResponse.json({ items: [operator(1), operator(2)] })),
    http.get('*/api/app/leases', ({ request }) => {
      const operatorId = new URL(request.url).searchParams.get('operatorId')
      requests.push(operatorId)
      return HttpResponse.json({ items: all.filter((x) => !operatorId || x.operatorId === operatorId) })
    }),
  )
  return requests
}

describe('LeasesPage', () => {
  it('filters leases by operator', async () => {
    const requests = answer()
    renderWithProviders(<LeasesPage />, setupGranted)

    expect(await screen.findByRole('row', { name: /Lease 1/ })).toBeInTheDocument()
    expect(screen.getByRole('row', { name: /Lease 2/ })).toBeInTheDocument()

    await userEvent.selectOptions(await screen.findByLabelText('Operator'), 'Operator 2')

    expect(await screen.findByRole('row', { name: /Lease 2/ })).toBeInTheDocument()
    expect(screen.queryByRole('row', { name: /Lease 1/ })).not.toBeInTheDocument()
    expect(requests).toEqual([null, 'op-2'])
  })

  it('shows each lease with its well count', async () => {
    answer()
    renderWithProviders(<LeasesPage />, setupGranted)

    const row = await screen.findByRole('row', { name: /Lease 1/ })
    expect(within(row).getByText('14')).toBeInTheDocument()
    expect(within(row).getByText('Operator 1')).toBeInTheDocument()
  })

  it('starts a new lease on the operator chosen in the filter and labels the ID as that operator does', async () => {
    const saved: unknown[] = []
    server.use(
      http.get('*/api/app/operators', () =>
        HttpResponse.json({ items: [operator(1), operator(2, { leaseIdLabel: 'Property no.' })] }),
      ),
      http.get('*/api/app/leases', () => HttpResponse.json({ items: [] })),
      http.post('*/api/app/leases', async ({ request }) => {
        saved.push(await request.json())
        return HttpResponse.json(lease(3))
      }),
    )
    renderWithProviders(<LeasesPage />, setupGranted)

    await screen.findByRole('option', { name: 'Operator 2' })
    await userEvent.selectOptions(screen.getByLabelText('Operator'), 'Operator 2')
    await userEvent.click(screen.getByRole('button', { name: 'New lease' }))
    const dialog = await screen.findByRole('dialog')
    await userEvent.type(within(dialog).getByLabelText('Name'), 'Bluff Unit')
    await userEvent.type(within(dialog).getByLabelText('Property no.'), 'P-77')
    await userEvent.type(within(dialog).getByLabelText('Regulatory district'), ' 08 ')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))

    await screen.findByText('No leases yet.')
    expect(saved).toEqual([
      { operatorId: 'op-2', name: 'Bluff Unit', officialName: null, regulatoryId: null, regulatoryDistrict: '08', companyLeaseId: 'P-77', comments: null },
    ])
  })
})
