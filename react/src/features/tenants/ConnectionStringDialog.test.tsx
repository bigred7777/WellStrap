import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it, vi } from 'vitest'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { TenantTier, type Tenant } from './api'
import { ConnectionStringDialog } from './ConnectionStringDialog'

const tenant: Tenant = {
  id: '1',
  name: 'acme',
  tier: TenantTier.Dedicated,
  isActive: true,
  maskedConnectionString: 'Server=db1;Password=****',
}

describe('ConnectionStringDialog', () => {
  it('never puts the saved connection string in the input', async () => {
    renderWithProviders(<ConnectionStringDialog tenant={tenant} open onOpenChange={() => {}} />)

    expect(await screen.findByLabelText('New connection string')).toHaveValue('')
    expect(screen.getByRole('dialog')).toHaveTextContent('acme')
  })

  it('saves the new connection string and closes', async () => {
    let body: unknown
    server.use(
      http.put('*/api/app/tenant-admin/1/connection-string', async ({ request }) => {
        body = await request.json()
        return new HttpResponse(null, { status: 204 })
      }),
    )
    const onOpenChange = vi.fn()
    renderWithProviders(<ConnectionStringDialog tenant={tenant} open onOpenChange={onOpenChange} />)

    await userEvent.type(await screen.findByLabelText('New connection string'), 'Server=db2;Database=acme')
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(onOpenChange).toHaveBeenCalledWith(false))
    expect(body).toEqual({ connectionString: 'Server=db2;Database=acme' })
  })

  it('shows the error and stays open when the server refuses it', async () => {
    server.use(
      http.put('*/api/app/tenant-admin/1/connection-string', () =>
        HttpResponse.json({ error: { message: 'Could not connect to the database: cannot open' } }, { status: 403 }),
      ),
    )
    const onOpenChange = vi.fn()
    renderWithProviders(<ConnectionStringDialog tenant={tenant} open onOpenChange={onOpenChange} />)

    await userEvent.type(await screen.findByLabelText('New connection string'), 'Server=bad')
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('cannot open')
    expect(onOpenChange).not.toHaveBeenCalledWith(false)
  })
})
