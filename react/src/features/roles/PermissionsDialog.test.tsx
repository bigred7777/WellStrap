import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it, vi } from 'vitest'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { PermissionsDialog } from './PermissionsDialog'

function permission(name: string, displayName: string, isGranted: boolean, parentName: string | null = null) {
  return { name, displayName, parentName, isGranted, allowedProviders: [], grantedProviders: [] }
}

const response = {
  entityDisplayName: 'pumper',
  groups: [
    {
      name: 'AbpIdentity',
      displayName: 'Identity management',
      permissions: [
        permission('AbpIdentity.Users', 'User management', true),
        permission('AbpIdentity.Users.Create', 'Create', true, 'AbpIdentity.Users'),
        permission('AbpIdentity.Users.Update', 'Edit', false, 'AbpIdentity.Users'),
        permission('AbpIdentity.Roles', 'Role management', false),
      ],
    },
    {
      name: 'WellStrap',
      displayName: 'WellStrap',
      permissions: [permission('WellStrap.Wells', 'Wells', false)],
    },
  ],
}

/** Answers the permissions request and records what is saved. */
function permissionsAre(body: object = response) {
  const saved: unknown[] = []
  const requested: URLSearchParams[] = []
  server.use(
    http.get('*/api/permission-management/permissions', ({ request }) => {
      requested.push(new URL(request.url).searchParams)
      return HttpResponse.json(body)
    }),
    http.put('*/api/permission-management/permissions', async ({ request }) => {
      requested.push(new URL(request.url).searchParams)
      saved.push(await request.json())
      return new HttpResponse(null, { status: 204 })
    }),
  )
  return { saved, requested }
}

function renderDialog(onOpenChange: (open: boolean) => void = () => {}) {
  renderWithProviders(<PermissionsDialog roleName="pumper" open onOpenChange={onOpenChange} />)
}

describe('PermissionsDialog', () => {
  it('asks for the permissions of the named role', async () => {
    const { requested } = permissionsAre()
    renderDialog()

    await screen.findByRole('checkbox', { name: 'User management' })
    expect(requested[0].get('providerName')).toBe('R')
    expect(requested[0].get('providerKey')).toBe('pumper')
    expect(screen.getByRole('dialog')).toHaveTextContent('pumper')
  })

  it('groups permissions by their group display name', async () => {
    permissionsAre()
    renderDialog()

    const identity = await screen.findByRole('group', { name: 'Identity management' })
    expect(within(identity).getByRole('checkbox', { name: 'User management' })).toBeChecked()
    expect(within(identity).getByRole('checkbox', { name: 'Role management' })).not.toBeChecked()
    expect(within(identity).queryByRole('checkbox', { name: 'Wells' })).not.toBeInTheDocument()
    expect(within(screen.getByRole('group', { name: 'WellStrap' })).getByRole('checkbox', { name: 'Wells' })).toBeInTheDocument()
  })

  it('shows child permissions indented under their parent', async () => {
    permissionsAre()
    renderDialog()

    const parent = (await screen.findByRole('checkbox', { name: 'User management' })).closest('li')!
    expect(within(parent).getByRole('checkbox', { name: 'Create' })).toBeChecked()
    expect(within(parent).getByRole('checkbox', { name: 'Edit' })).not.toBeChecked()
    // "Role management" is a sibling, not a child.
    expect(within(parent).queryByRole('checkbox', { name: 'Role management' })).not.toBeInTheDocument()
  })

  it('sends only changed permissions on save', async () => {
    const { saved, requested } = permissionsAre()
    const onOpenChange = vi.fn()
    renderDialog(onOpenChange)

    await userEvent.click(await screen.findByRole('checkbox', { name: 'Edit' }))
    await userEvent.click(screen.getByRole('checkbox', { name: 'Wells' }))
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(onOpenChange).toHaveBeenCalledWith(false))
    expect(saved).toEqual([
      {
        permissions: [
          { name: 'AbpIdentity.Users.Update', isGranted: true },
          { name: 'WellStrap.Wells', isGranted: true },
        ],
      },
    ])
    expect(requested.at(-1)?.get('providerName')).toBe('R')
    expect(requested.at(-1)?.get('providerKey')).toBe('pumper')
  })

  it('sends nothing for a permission ticked and then unticked again', async () => {
    const { saved } = permissionsAre()
    const onOpenChange = vi.fn()
    renderDialog(onOpenChange)

    const wells = await screen.findByRole('checkbox', { name: 'Wells' })
    await userEvent.click(wells)
    await userEvent.click(wells)
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(onOpenChange).toHaveBeenCalledWith(false))
    expect(saved).toEqual([])
  })

  it('unticking a parent unticks its children', async () => {
    const { saved } = permissionsAre()
    renderDialog()

    await userEvent.click(await screen.findByRole('checkbox', { name: 'User management' }))

    expect(screen.getByRole('checkbox', { name: 'Create' })).not.toBeChecked()

    await userEvent.click(screen.getByRole('button', { name: 'Save' }))
    await waitFor(() =>
      expect(saved).toEqual([
        {
          permissions: [
            { name: 'AbpIdentity.Users', isGranted: false },
            { name: 'AbpIdentity.Users.Create', isGranted: false },
          ],
        },
      ]),
    )
  })

  it('ticking a child ticks its parent, since the child is useless without it', async () => {
    permissionsAre({
      entityDisplayName: 'pumper',
      groups: [
        {
          name: 'G',
          displayName: 'Group',
          permissions: [permission('P', 'Parent', false), permission('P.C', 'Child', false, 'P')],
        },
      ],
    })
    renderDialog()

    await userEvent.click(await screen.findByRole('checkbox', { name: 'Child' }))

    expect(screen.getByRole('checkbox', { name: 'Parent' })).toBeChecked()
  })

  it('shows the error and stays open when saving fails', async () => {
    server.use(
      http.get('*/api/permission-management/permissions', () => HttpResponse.json(response)),
      http.put('*/api/permission-management/permissions', () =>
        HttpResponse.json({ error: { message: 'You are not allowed to do that.' } }, { status: 403 }),
      ),
    )
    const onOpenChange = vi.fn()
    renderDialog(onOpenChange)

    await userEvent.click(await screen.findByRole('checkbox', { name: 'Wells' }))
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('You are not allowed to do that.')
    expect(onOpenChange).not.toHaveBeenCalledWith(false)
  })
})
