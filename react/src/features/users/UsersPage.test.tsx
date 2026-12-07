import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { UsersPage } from './UsersPage'

const view = { grantedPolicies: { 'AbpIdentity.Users': true } }
const all = {
  grantedPolicies: { 'AbpIdentity.Users': true, 'AbpIdentity.Users.Create': true, 'AbpIdentity.Users.Update': true },
}

function user(n: number, overrides: object = {}) {
  return {
    id: `id-${n}`,
    userName: `user${n}`,
    email: `user${n}@acme.test`,
    name: null,
    surname: null,
    phoneNumber: null,
    isActive: true,
    lockoutEnabled: true,
    concurrencyStamp: `stamp-${n}`,
    ...overrides,
  }
}

/** Answers the list request and records each request's query string. */
function listReturns(items: object[], totalCount = items.length) {
  const requests: URLSearchParams[] = []
  server.use(
    http.get('*/api/identity/users', ({ request }) => {
      requests.push(new URL(request.url).searchParams)
      return HttpResponse.json({ totalCount, items })
    }),
  )
  return requests
}

describe('UsersPage', () => {
  it('lists users with name, email and active state', async () => {
    listReturns([user(1), user(2, { isActive: false })])
    renderWithProviders(<UsersPage />, view)

    const first = await screen.findByRole('row', { name: /user1/ })
    expect(within(first).getByText('user1@acme.test')).toBeInTheDocument()
    expect(within(first).getByText('Active')).toBeInTheDocument()
    expect(within(screen.getByRole('row', { name: /user2/ })).getByText('Inactive')).toBeInTheDocument()
  })

  it('says so when no user matches', async () => {
    listReturns([])
    renderWithProviders(<UsersPage />, view)

    expect(await screen.findByText('No users found.')).toBeInTheDocument()
  })

  it('shows the error when the list cannot be loaded', async () => {
    server.use(
      http.get('*/api/identity/users', () =>
        HttpResponse.json({ error: { message: 'You are not allowed to do that.' } }, { status: 403 }),
      ),
    )
    renderWithProviders(<UsersPage />, view)

    expect(await screen.findByRole('alert')).toHaveTextContent('You are not allowed to do that.')
  })

  it('searches by sending the filter to the server', async () => {
    const requests = listReturns([user(1)])
    renderWithProviders(<UsersPage />, view)
    await screen.findByRole('row', { name: /user1/ })

    await userEvent.type(screen.getByLabelText('Search users'), 'smith')
    await userEvent.click(screen.getByRole('button', { name: 'Search' }))

    await waitFor(() => expect(requests.at(-1)?.get('filter')).toBe('smith'))
    expect(requests.at(-1)?.get('skipCount')).toBe('0')
  })

  it('pages 20 at a time', async () => {
    const requests = listReturns(
      Array.from({ length: 20 }, (_, i) => user(i + 1)),
      45,
    )
    renderWithProviders(<UsersPage />, view)

    expect(await screen.findByText('Showing 1 to 20 of 45')).toBeInTheDocument()
    expect(requests[0].get('maxResultCount')).toBe('20')
    expect(requests[0].get('skipCount')).toBe('0')
    expect(screen.getByRole('button', { name: 'Previous' })).toBeDisabled()

    await userEvent.click(screen.getByRole('button', { name: 'Next' }))

    await waitFor(() => expect(requests.at(-1)?.get('skipCount')).toBe('20'))
    expect(await screen.findByText('Showing 21 to 40 of 45')).toBeInTheDocument()
  })

  it('disables Next on the last page', async () => {
    listReturns([user(1), user(2)], 2)
    renderWithProviders(<UsersPage />, view)

    await screen.findByRole('row', { name: /user1/ })
    expect(screen.getByRole('button', { name: 'Next' })).toBeDisabled()
  })

  it('hides New user without the create permission and Edit without the update permission', async () => {
    listReturns([user(1)])
    renderWithProviders(<UsersPage />, view)

    await screen.findByRole('row', { name: /user1/ })
    expect(screen.queryByRole('button', { name: 'New user' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Edit' })).not.toBeInTheDocument()
  })

  it('opens the dialog for a new user and for an existing one', async () => {
    listReturns([user(1)])
    server.use(
      http.get('*/api/identity/users/assignable-roles', () => HttpResponse.json({ items: [] })),
      http.get('*/api/identity/users/id-1/roles', () => HttpResponse.json({ items: [] })),
    )
    renderWithProviders(<UsersPage />, all)

    await userEvent.click(await screen.findByRole('button', { name: 'New user' }))
    expect(screen.getByRole('dialog', { name: 'New user' })).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Cancel' }))

    await userEvent.click(screen.getByRole('button', { name: 'Edit' }))
    expect(await screen.findByRole('dialog', { name: 'Edit user1' })).toBeInTheDocument()
  })
})
