import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { delay, http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { SetupLayout } from '@/features/setup/SetupLayout'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { DemoDataPage } from './DemoDataPage'

const granted = { grantedPolicies: { 'WellStrap.Setup': true, 'WellStrap.DemoData': true } }

function statusReturns(canLoad: boolean, wellCount: number) {
  server.use(http.get('*/api/app/demo-data/status', () => HttpResponse.json({ canLoad, wellCount })))
}

describe('DemoDataPage', () => {
  it('offers "Load demo data" when the tenant has no wells', async () => {
    statusReturns(true, 0)
    renderWithProviders(<DemoDataPage />, granted)

    expect(await screen.findByRole('button', { name: 'Load demo data' })).toBeEnabled()
  })

  it('explains that demo data cannot be added once the tenant has wells, and shows no button', async () => {
    statusReturns(false, 12)
    renderWithProviders(<DemoDataPage />, granted)

    expect(await screen.findByText(/already has 12 wells/)).toBeInTheDocument()
    expect(screen.getByText(/only be loaded while there are none/)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Load demo data/ })).not.toBeInTheDocument()
  })

  it('disables the button and shows progress while loading', async () => {
    statusReturns(true, 0)
    let calls = 0
    server.use(
      http.post('*/api/app/demo-data/load', async () => {
        calls++
        await delay(200)
        return new HttpResponse(null, { status: 204 })
      }),
    )
    renderWithProviders(<DemoDataPage />, granted)

    await userEvent.click(await screen.findByRole('button', { name: 'Load demo data' }))

    const busy = await screen.findByRole('button', { name: 'Loading demo data…' })
    expect(busy).toBeDisabled()
    expect(screen.getByText(/Creating 300 wells/)).toBeInTheDocument()
    await userEvent.click(busy)
    await screen.findByText('Demo data is loaded.')
    expect(calls).toBe(1)
  })

  it('links to the well list when loading finishes', async () => {
    statusReturns(true, 0)
    server.use(http.post('*/api/app/demo-data/load', () => new HttpResponse(null, { status: 204 })))
    renderWithProviders(<DemoDataPage />, granted)

    await userEvent.click(await screen.findByRole('button', { name: 'Load demo data' }))

    expect(await screen.findByRole('link', { name: 'Open the well list' })).toHaveAttribute('href', '/wells')
    expect(screen.queryByRole('button', { name: /Load demo data/ })).not.toBeInTheDocument()
  })

  it('shows the refusal when the server says a load is already running', async () => {
    statusReturns(true, 0)
    server.use(
      http.post('*/api/app/demo-data/load', () =>
        HttpResponse.json(
          { error: { code: 'WellStrap:DemoData:AlreadyRunning', message: 'Demo data is already being loaded.' } },
          { status: 403 },
        ),
      ),
    )
    renderWithProviders(<DemoDataPage />, granted)

    await userEvent.click(await screen.findByRole('button', { name: 'Load demo data' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Demo data is already being loaded.')
  })

  it('is absent from the navigation without the WellStrap.DemoData permission', async () => {
    const without = renderWithProviders(<SetupLayout />, { grantedPolicies: { 'WellStrap.Setup': true } })
    expect(await screen.findByRole('link', { name: 'Lists' })).toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Demo data' })).not.toBeInTheDocument()
    without.unmount()

    renderWithProviders(<SetupLayout />, granted)
    expect(await screen.findByRole('link', { name: 'Demo data' })).toHaveAttribute('href', '/setup/demo-data')
  })
})
