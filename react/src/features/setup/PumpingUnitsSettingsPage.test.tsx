import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { PumpingUnitsSettingsPage } from './PumpingUnitsSettingsPage'
import { SetupLayout } from './SetupLayout'
import { refusal, setupGranted } from './testData'

describe('PumpingUnitsSettingsPage', () => {
  it('shows the interval and saves a new one', async () => {
    const sent: unknown[] = []
    server.use(
      http.get('*/api/app/pumping-units/settings', () => HttpResponse.json({ intervalMonths: 12 })),
      http.put('*/api/app/pumping-units/settings', async ({ request }) => {
        sent.push(await request.json())
        return sent.length === 1
          ? refusal('WellStrap:PumpingUnit:IntervalOutOfRange', 'The inspection interval is between 1 and 60 months.')
          : HttpResponse.json({ intervalMonths: 6 })
      }),
    )
    renderWithProviders(<PumpingUnitsSettingsPage />, setupGranted)

    const field = await screen.findByLabelText('Inspection interval (months)')
    await waitFor(() => expect(field).toHaveValue('12'))
    await userEvent.clear(field)
    await userEvent.type(field, '6')
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))
    expect(await screen.findByText('The inspection interval is between 1 and 60 months.')).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))
    expect(await screen.findByText('Saved. A unit is now due 6 months after its last inspection.')).toBeInTheDocument()
    expect(sent).toEqual([{ intervalMonths: 6 }, { intervalMonths: 6 }])
  })

  it('is reached from the setup links', async () => {
    renderWithProviders(<SetupLayout />, { ...setupGranted, route: '/setup/operators' })
    expect(await screen.findByRole('link', { name: 'Pumping units' })).toHaveAttribute('href', '/setup/pumping-units')
  })
})
