import { screen, waitFor } from '@testing-library/react'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { AccessNote } from './AccessNote'
import { accessKinds } from './myAccess'

const mine = (body: object) => server.use(http.get('*/api/app/user-access/mine', () => HttpResponse.json(body)))

describe('AccessNote', () => {
  it('says nothing to someone who is not limited', async () => {
    let asked = 0
    server.use(http.get('*/api/app/user-access/mine', () => (asked++, HttpResponse.json({ isLimited: false, assigned: [] }))))
    const { container } = renderWithProviders(<AccessNote />)
    await waitFor(() => expect(asked).toBe(1))
    expect(container).toBeEmptyDOMElement()
  })

  it('says what a limited user is limited to, by kind', async () => {
    mine({
      isLimited: true,
      assigned: [
        { kind: accessKinds.route, name: 'North Loop' },
        { kind: accessKinds.route, name: 'South Loop' },
        { kind: accessKinds.foreman, name: 'Rosa Delacroix' },
      ],
    })
    renderWithProviders(<AccessNote />)
    const note = await screen.findByRole('note')
    expect(note).toHaveTextContent('Your access is limited to: North Loop, South Loop (routes); Rosa Delacroix (foreman). Wells elsewhere are not shown.')
  })

  it('tells a limited user with nothing assigned to ask an administrator', async () => {
    mine({ isLimited: true, assigned: [] })
    renderWithProviders(<AccessNote />)
    const note = await screen.findByRole('note')
    expect(note).toHaveTextContent('Nothing has been assigned to you yet.')
    expect(note).toHaveTextContent('Ask an administrator.')
  })
})
