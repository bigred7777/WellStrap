import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { TenantsPage } from './TenantsPage'

const view = { grantedPolicies: { 'WellStrap.Tenants': true } }
const manage = { grantedPolicies: { 'WellStrap.Tenants': true, 'WellStrap.Tenants.Manage': true } }

const acme = { id: '1', name: 'acme', tier: 1, isActive: true, maskedConnectionString: 'Server=db1;Password=****', timeZone: 'America/Denver', timeZoneDisplay: 'Mountain (Denver)', serverTimeZone: 'UTC' }
const beta = { id: '2', name: 'beta', tier: 0, isActive: false, maskedConnectionString: '', timeZone: null, timeZoneDisplay: null, serverTimeZone: 'UTC' }

function listReturns(...items: object[]) {
  server.use(http.get('*/api/app/tenant-admin', () => HttpResponse.json({ items })))
}

describe('TenantsPage', () => {
  it('lists tenants with tier, state and masked connection string', async () => {
    listReturns(acme, beta)
    renderWithProviders(<TenantsPage />, view)

    const acmeRow = await screen.findByRole('row', { name: /acme/ })
    expect(within(acmeRow).getByText('Dedicated')).toBeInTheDocument()
    expect(within(acmeRow).getByText('Active')).toBeInTheDocument()
    expect(within(acmeRow).getByText(/Password=\*\*\*\*/)).toBeInTheDocument()

    const betaRow = screen.getByRole('row', { name: /beta/ })
    expect(within(betaRow).getByText('Shared')).toBeInTheDocument()
    expect(within(betaRow).getByText('Inactive')).toBeInTheDocument()
  })

  it('shows each tenant\'s time zone, and says when one has none', async () => {
    listReturns(acme, beta)
    renderWithProviders(<TenantsPage />, view)

    expect(within(await screen.findByRole('row', { name: /acme/ })).getByText('Mountain (Denver)')).toBeInTheDocument()
    expect(within(screen.getByRole('row', { name: /beta/ })).getByText("Not set: the server's, UTC")).toBeInTheDocument()
    expect(screen.getByRole('columnheader', { name: 'Time zone' })).toBeInTheDocument()
  })

  it('says so when there are no tenants yet', async () => {
    listReturns()
    renderWithProviders(<TenantsPage />, view)

    expect(await screen.findByText('No tenants yet.')).toBeInTheDocument()
  })

  it('shows the error when the list cannot be loaded', async () => {
    server.use(
      http.get('*/api/app/tenant-admin', () =>
        HttpResponse.json({ error: { message: 'You are not allowed to do that.' } }, { status: 403 }),
      ),
    )
    renderWithProviders(<TenantsPage />, view)

    expect(await screen.findByRole('alert')).toHaveTextContent('You are not allowed to do that.')
  })

  it('hides create and row actions without the manage permission', async () => {
    listReturns(acme, beta)
    renderWithProviders(<TenantsPage />, view)

    await screen.findByRole('row', { name: /acme/ })
    expect(screen.queryByRole('button', { name: 'New tenant' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Deactivate' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Activate' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Change connection string' })).not.toBeInTheDocument()
  })

  it('offers the connection string action only for dedicated tenants', async () => {
    listReturns(acme, beta)
    renderWithProviders(<TenantsPage />, manage)

    const acmeRow = await screen.findByRole('row', { name: /acme/ })
    expect(within(acmeRow).getByRole('button', { name: 'Change connection string' })).toBeInTheDocument()
    expect(
      within(screen.getByRole('row', { name: /beta/ })).queryByRole('button', { name: 'Change connection string' }),
    ).not.toBeInTheDocument()
  })

  it('deactivates a tenant only after a confirmation that names it', async () => {
    listReturns(acme)
    let called = false
    server.use(
      http.post('*/api/app/tenant-admin/1/deactivate', () => {
        called = true
        return new HttpResponse(null, { status: 204 })
      }),
    )
    renderWithProviders(<TenantsPage />, manage)

    await userEvent.click(await screen.findByRole('button', { name: 'Deactivate' }))

    const dialog = screen.getByRole('dialog')
    expect(dialog).toHaveTextContent('acme')
    expect(called).toBe(false)

    await userEvent.click(within(dialog).getByRole('button', { name: 'Deactivate' }))

    await waitFor(() => expect(called).toBe(true))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
  })

  it('does nothing when the deactivation is cancelled', async () => {
    listReturns(acme)
    renderWithProviders(<TenantsPage />, manage)

    await userEvent.click(await screen.findByRole('button', { name: 'Deactivate' }))
    await userEvent.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Cancel' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    // No request handler exists for deactivate, so a request here would fail the test.
  })

  it('activates an inactive tenant', async () => {
    listReturns(beta)
    let called = false
    server.use(
      http.post('*/api/app/tenant-admin/2/activate', () => {
        called = true
        return new HttpResponse(null, { status: 204 })
      }),
    )
    renderWithProviders(<TenantsPage />, manage)

    await userEvent.click(await screen.findByRole('button', { name: 'Activate' }))

    await waitFor(() => expect(called).toBe(true))
  })

  it('opens the create dialog from New tenant', async () => {
    listReturns()
    renderWithProviders(<TenantsPage />, manage)

    await userEvent.click(await screen.findByRole('button', { name: 'New tenant' }))

    expect(screen.getByRole('dialog', { name: 'New tenant' })).toBeInTheDocument()
  })
})
