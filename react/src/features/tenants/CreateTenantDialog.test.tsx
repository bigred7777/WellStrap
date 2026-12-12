import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { zoneChoices } from '@/features/setup/testData'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { CreateTenantDialog } from './CreateTenantDialog'

const manage = { grantedPolicies: { 'WellStrap.Tenants': true, 'WellStrap.Tenants.Manage': true } }

async function fillBasics() {
  await userEvent.type(await screen.findByLabelText('Name'), 'acme')
  await userEvent.type(screen.getByLabelText('Administrator email'), 'admin@acme.test')
  await userEvent.type(screen.getByLabelText('Administrator password'), '1q2w3E*')
}

describe('CreateTenantDialog', () => {
  beforeEach(() => server.use(http.get('*/api/app/time-zone/choices', () => HttpResponse.json(zoneChoices))))

  it('requires a connection string only for the dedicated tier', async () => {
    renderWithProviders(<CreateTenantDialog open onOpenChange={() => {}} />, manage)

    expect(await screen.findByLabelText('Tier')).toHaveValue('0')
    expect(screen.queryByLabelText('Connection string')).not.toBeInTheDocument()

    await userEvent.selectOptions(screen.getByLabelText('Tier'), 'Dedicated')

    expect(screen.getByLabelText('Connection string')).toBeRequired()
  })

  it('creates a shared tenant and closes', async () => {
    let body: unknown
    server.use(
      http.post('*/api/app/tenant-admin', async ({ request }) => {
        body = await request.json()
        return HttpResponse.json({ id: '9', name: 'acme', tier: 0, isActive: true, maskedConnectionString: '' })
      }),
    )
    const onOpenChange = vi.fn()
    renderWithProviders(<CreateTenantDialog open onOpenChange={onOpenChange} />, manage)

    await fillBasics()
    await userEvent.click(screen.getByRole('button', { name: 'Create tenant' }))

    await waitFor(() => expect(onOpenChange).toHaveBeenCalledWith(false))
    expect(body).toEqual({
      name: 'acme',
      tier: 0,
      adminEmailAddress: 'admin@acme.test',
      adminPassword: '1q2w3E*',
      connectionString: null,
      // The field stands on the server's zone until another is chosen.
      timeZone: 'America/Chicago',
    })
  })

  it('sends the zone that was chosen', async () => {
    let body: { timeZone?: string } = {}
    server.use(
      http.post('*/api/app/tenant-admin', async ({ request }) => {
        body = (await request.json()) as typeof body
        return HttpResponse.json({ id: '9', name: 'acme', tier: 0, isActive: true, maskedConnectionString: '' })
      }),
    )
    renderWithProviders(<CreateTenantDialog open onOpenChange={() => {}} />, manage)

    await fillBasics()
    const zone = screen.getByLabelText('Time zone')
    await waitFor(() => expect(zone).toHaveValue('America/Chicago'))
    expect(zone).toBeRequired()
    expect(zone).toHaveAccessibleDescription(/decides what counts as today and now for everyone in the tenant/)
    await userEvent.selectOptions(zone, 'Mountain (Denver)')
    await userEvent.click(screen.getByRole('button', { name: 'Create tenant' }))

    await waitFor(() => expect(body.timeZone).toBe('America/Denver'))
  })

  it('sends the connection string for a dedicated tenant', async () => {
    let body: { tier?: number; connectionString?: string } = {}
    server.use(
      http.post('*/api/app/tenant-admin', async ({ request }) => {
        body = (await request.json()) as typeof body
        return HttpResponse.json({ id: '9', name: 'acme', tier: 1, isActive: true, maskedConnectionString: '' })
      }),
    )
    renderWithProviders(<CreateTenantDialog open onOpenChange={() => {}} />, manage)

    await fillBasics()
    await userEvent.selectOptions(screen.getByLabelText('Tier'), 'Dedicated')
    await userEvent.type(screen.getByLabelText('Connection string'), 'Server=db1;Database=acme')
    await userEvent.click(screen.getByRole('button', { name: 'Create tenant' }))

    await waitFor(() => expect(body.tier).toBe(1))
    expect(body.connectionString).toBe('Server=db1;Database=acme')
  })

  it("shows the server's message when the connection test fails", async () => {
    server.use(
      http.post('*/api/app/tenant-admin/test-connection', () =>
        HttpResponse.json({ succeeded: false, error: 'cannot open' }),
      ),
    )
    renderWithProviders(<CreateTenantDialog open onOpenChange={() => {}} />, manage)

    await userEvent.selectOptions(await screen.findByLabelText('Tier'), 'Dedicated')
    await userEvent.type(screen.getByLabelText('Connection string'), 'Server=x')
    await userEvent.click(screen.getByRole('button', { name: 'Test connection' }))

    expect(await screen.findByText('cannot open')).toBeInTheDocument()
  })

  it('says the connection works when the test succeeds', async () => {
    let tested: unknown
    server.use(
      http.post('*/api/app/tenant-admin/test-connection', async ({ request }) => {
        tested = await request.json()
        return HttpResponse.json({ succeeded: true, error: null })
      }),
    )
    renderWithProviders(<CreateTenantDialog open onOpenChange={() => {}} />, manage)

    await userEvent.selectOptions(await screen.findByLabelText('Tier'), 'Dedicated')
    await userEvent.type(screen.getByLabelText('Connection string'), 'Server=db1')
    await userEvent.click(screen.getByRole('button', { name: 'Test connection' }))

    expect(await screen.findByText('Connection succeeded.')).toBeInTheDocument()
    expect(tested).toEqual({ connectionString: 'Server=db1' })
  })

  it('shows the error and keeps the dialog open when create fails', async () => {
    server.use(
      http.post('*/api/app/tenant-admin', () =>
        HttpResponse.json(
          { error: { code: 'WellStrap:Tenant:ConnectionFailed', message: 'Could not connect to the database.' } },
          { status: 403 },
        ),
      ),
    )
    const onOpenChange = vi.fn()
    renderWithProviders(<CreateTenantDialog open onOpenChange={onOpenChange} />, manage)

    await fillBasics()
    await userEvent.click(screen.getByRole('button', { name: 'Create tenant' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Could not connect to the database.')
    expect(screen.getByRole('dialog')).toBeInTheDocument()
    expect(onOpenChange).not.toHaveBeenCalledWith(false)
    // What the user typed is still there to correct.
    expect(screen.getByLabelText('Name')).toHaveValue('acme')
  })

  it('explains that the name is the web address', async () => {
    renderWithProviders(<CreateTenantDialog open onOpenChange={() => {}} />, manage)

    expect(await screen.findByLabelText('Name')).toHaveAttribute('pattern', '[a-z0-9]([a-z0-9-]*[a-z0-9])?')
    expect(screen.getByText(/lowercase letters, digits and hyphens/)).toBeInTheDocument()
  })
})
