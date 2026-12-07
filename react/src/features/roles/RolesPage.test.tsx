import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it, vi } from 'vitest'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { RoleDialog } from './RoleDialog'
import { RolesPage } from './RolesPage'
import type { Role } from './api'

const view = { grantedPolicies: { 'AbpIdentity.Roles': true } }
const all = {
  grantedPolicies: {
    'AbpIdentity.Roles': true,
    'AbpIdentity.Roles.Create': true,
    'AbpIdentity.Roles.Update': true,
    'AbpIdentity.Roles.Delete': true,
    'AbpIdentity.Roles.ManagePermissions': true,
  },
}

const admin: Role = { id: 'r1', name: 'admin', isDefault: false, isStatic: true, isPublic: true, concurrencyStamp: 's1' }
const pumper: Role = { id: 'r2', name: 'pumper', isDefault: true, isStatic: false, isPublic: true, concurrencyStamp: 's2' }

function listReturns(...items: Role[]) {
  server.use(http.get('*/api/identity/roles/all', () => HttpResponse.json({ items })))
}

describe('RolesPage', () => {
  it('lists roles and marks built-in and default roles', async () => {
    listReturns(admin, pumper)
    renderWithProviders(<RolesPage />, view)

    const adminRow = await screen.findByRole('row', { name: /admin/ })
    expect(within(adminRow).getByText('Built-in')).toBeInTheDocument()
    const pumperRow = screen.getByRole('row', { name: /pumper/ })
    expect(within(pumperRow).getByText('Default')).toBeInTheDocument()
    expect(within(pumperRow).queryByText('Built-in')).not.toBeInTheDocument()
  })

  it('offers no Delete for a built-in role', async () => {
    listReturns(admin, pumper)
    renderWithProviders(<RolesPage />, all)

    const adminRow = await screen.findByRole('row', { name: /admin/ })
    expect(within(adminRow).queryByRole('button', { name: 'Delete' })).not.toBeInTheDocument()
    expect(within(screen.getByRole('row', { name: /pumper/ })).getByRole('button', { name: 'Delete' })).toBeInTheDocument()
  })

  it('hides every action without the matching permission', async () => {
    listReturns(admin, pumper)
    renderWithProviders(<RolesPage />, view)

    await screen.findByRole('row', { name: /pumper/ })
    for (const name of ['New role', 'Edit', 'Delete', 'Permissions']) {
      expect(screen.queryByRole('button', { name })).not.toBeInTheDocument()
    }
  })

  it('hides the Permissions action without ManagePermissions', async () => {
    listReturns(pumper)
    renderWithProviders(<RolesPage />, {
      grantedPolicies: { 'AbpIdentity.Roles': true, 'AbpIdentity.Roles.Update': true },
    })

    await screen.findByRole('button', { name: 'Edit' })
    expect(screen.queryByRole('button', { name: 'Permissions' })).not.toBeInTheDocument()
  })

  it('asks for confirmation, naming the role, before deleting', async () => {
    listReturns(pumper)
    let deleted = false
    server.use(
      http.delete('*/api/identity/roles/r2', () => {
        deleted = true
        return new HttpResponse(null, { status: 204 })
      }),
    )
    renderWithProviders(<RolesPage />, all)

    await userEvent.click(await screen.findByRole('button', { name: 'Delete' }))

    const dialog = screen.getByRole('dialog')
    expect(dialog).toHaveTextContent('pumper')
    expect(deleted).toBe(false)

    await userEvent.click(within(dialog).getByRole('button', { name: 'Delete role' }))

    await waitFor(() => expect(deleted).toBe(true))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
  })

  it('shows why a role could not be deleted', async () => {
    listReturns(pumper)
    server.use(
      http.delete('*/api/identity/roles/r2', () =>
        HttpResponse.json({ error: { message: 'The role is in use.' } }, { status: 403 }),
      ),
    )
    renderWithProviders(<RolesPage />, all)

    await userEvent.click(await screen.findByRole('button', { name: 'Delete' }))
    await userEvent.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Delete role' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('The role is in use.')
  })

  it('says so when there are no roles', async () => {
    listReturns()
    renderWithProviders(<RolesPage />, view)

    expect(await screen.findByText('No roles yet.')).toBeInTheDocument()
  })
})

describe('RoleDialog', () => {
  it('creates a role', async () => {
    let body: unknown
    server.use(
      http.post('*/api/identity/roles', async ({ request }) => {
        body = await request.json()
        return HttpResponse.json(pumper)
      }),
    )
    const onOpenChange = vi.fn()
    renderWithProviders(<RoleDialog open onOpenChange={onOpenChange} />)

    await userEvent.type(await screen.findByLabelText('Name'), 'foreman')
    await userEvent.click(screen.getByLabelText('Give this role to new users'))
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(onOpenChange).toHaveBeenCalledWith(false))
    expect(body).toEqual({ name: 'foreman', isDefault: true, isPublic: true })
  })

  it('renames a role, sending its concurrency stamp', async () => {
    let body: unknown
    server.use(
      http.put('*/api/identity/roles/r2', async ({ request }) => {
        body = await request.json()
        return HttpResponse.json(pumper)
      }),
    )
    renderWithProviders(<RoleDialog role={pumper} open onOpenChange={() => {}} />)

    const name = await screen.findByLabelText('Name')
    expect(name).toHaveValue('pumper')
    await userEvent.clear(name)
    await userEvent.type(name, 'lease operator')
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() =>
      expect(body).toEqual({ name: 'lease operator', isDefault: true, isPublic: true, concurrencyStamp: 's2' }),
    )
  })

  it('does not let a built-in role be renamed', async () => {
    renderWithProviders(<RoleDialog role={admin} open onOpenChange={() => {}} />)

    expect(await screen.findByLabelText('Name')).toBeDisabled()
  })

  it("shows the server's message when the name is taken", async () => {
    server.use(
      http.post('*/api/identity/roles', () =>
        HttpResponse.json({ error: { message: "Role name 'pumper' is already taken." } }, { status: 403 }),
      ),
    )
    renderWithProviders(<RoleDialog open onOpenChange={() => {}} />)

    await userEvent.type(await screen.findByLabelText('Name'), 'pumper')
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('alert')).toHaveTextContent("Role name 'pumper' is already taken.")
  })
})
