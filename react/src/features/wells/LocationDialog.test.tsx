import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import type { Wellbore } from './api'
import { LocationDialog } from './LocationDialog'
import { fieldEntry, overview, wellbore } from './testData'

const bore = (overrides: object = {}) => wellbore(1, [], { name: 'Original hole', totalDepth: 6240, ...overrides }) as unknown as Wellbore

function setUp(target: Wellbore, answer?: () => Response) {
  const sent: { path: string; body: unknown }[] = []
  server.use(
    http.put('*/api/app/wells/well-1/wellbore-location/:wellboreId', async ({ request, params }) => {
      sent.push({ path: String(params.wellboreId), body: await request.json() })
      return answer ? answer() : HttpResponse.json(overview())
    }),
  )
  let closed = 0
  renderWithProviders(<LocationDialog wellId="well-1" wellbore={target} onClose={() => closed++} />, fieldEntry)
  return { sent, closed: () => closed }
}

describe('LocationDialog', () => {
  it('shows the two fields with what is recorded and sends only those', async () => {
    const target = bore({ generalLocation: '4 mi NE of Loco Hills', drivingDirections: 'Lease road north.' })
    const { sent, closed } = setUp(target)

    expect(await screen.findByRole('dialog', { name: 'Location · Wellbore 1' })).toBeInTheDocument()
    expect(screen.getByLabelText('General location')).toHaveValue('4 mi NE of Loco Hills')
    const directions = screen.getByLabelText('Driving directions')
    expect(directions).toHaveValue('Lease road north.')
    expect(screen.getAllByRole('textbox')).toHaveLength(2)

    await userEvent.type(directions, ' Second cattle guard, east.')
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(closed()).toBe(1))
    expect(sent).toEqual([
      { path: target.id, body: { generalLocation: '4 mi NE of Loco Hills', drivingDirections: 'Lease road north. Second cattle guard, east.' } },
    ])
  })

  it('sends nothing as null when both are cleared, and starts empty when nothing is recorded', async () => {
    const { sent, closed } = setUp(bore())
    expect(await screen.findByLabelText('General location')).toHaveValue('')
    await userEvent.type(screen.getByLabelText('General location'), '  ')
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(closed()).toBe(1))
    expect(sent[0].body).toEqual({ generalLocation: null, drivingDirections: null })
  })

  it('shows a refusal and stays open', async () => {
    const { closed } = setUp(bore(), () =>
      HttpResponse.json({ error: { code: 'Volo.Authorization:010001', message: 'You are not allowed to change this.' } }, { status: 403 }),
    )
    await userEvent.click(await screen.findByRole('button', { name: 'Save' }))
    expect(await screen.findByText('You are not allowed to change this.')).toBeInTheDocument()
    expect(closed()).toBe(0)

    await userEvent.click(screen.getByRole('button', { name: 'Cancel' }))
    expect(closed()).toBe(1)
  })
})
