import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { delay, http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { SetupLayout } from '@/features/setup/SetupLayout'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { DemoDataPage } from './DemoDataPage'

const granted = { grantedPolicies: { 'WellStrap.Setup': true, 'WellStrap.DemoData': true } }

function statusReturns(canLoad: boolean, wellCount: number, canAddDetail = false, canAddGauging = false, canAddTests = false, canAddAllocations = false) {
  server.use(
    http.get('*/api/app/demo-data/status', () => HttpResponse.json({ canLoad, wellCount, canAddDetail, canAddGauging, canAddTests, canAddAllocations })),
    http.get('*/api/app/wells', () => HttpResponse.json({ totalCount: 0, items: [] })),
  )
}

const demoWell = (id: string, leaseName: string, wellNumber: string) => ({ id, leaseName, wellNumber })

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
    expect(screen.getByText(/Creating 300 wells, their downhole records, the batteries. gauging, well tests and injection/)).toBeInTheDocument()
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

  it('offers "Add demo well detail" when the tenant has demo wells without it', async () => {
    statusReturns(false, 300, true)
    renderWithProviders(<DemoDataPage />, granted)

    expect(await screen.findByRole('button', { name: 'Add demo well detail' })).toBeEnabled()
    expect(screen.getByText(/Only the demo wells are touched/)).toBeInTheDocument()
    expect(screen.getByText(/already has 300 wells/)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Load demo data/ })).not.toBeInTheDocument()
  })

  it('offers nothing more once the detail is loaded', async () => {
    statusReturns(false, 300, false)
    renderWithProviders(<DemoDataPage />, granted)

    expect(await screen.findByText(/already has 300 wells/)).toBeInTheDocument()
    expect(screen.queryAllByRole('button')).toHaveLength(0)
  })

  it("shows progress and then links to a well's strings tab", async () => {
    statusReturns(false, 300, true)
    let calls = 0
    server.use(
      http.post('*/api/app/demo-data/detail', async () => {
        calls++
        await delay(200)
        return new HttpResponse(null, { status: 204 })
      }),
      http.get('*/api/app/wells', ({ request }) => {
        const filter = new URL(request.url).searchParams.get('filter')
        return HttpResponse.json({
          totalCount: 3,
          items:
            filter === 'Mesa Verde Unit'
              ? [demoWell('w-19', 'Mesa Verde Unit', '19'), demoWell('w-9', 'Mesa Verde Unit', '9'), demoWell('w-x', 'Mesa Verde Unit North', '9')]
              : [],
        })
      }),
    )
    renderWithProviders(<DemoDataPage />, granted)

    await userEvent.click(await screen.findByRole('button', { name: 'Add demo well detail' }))
    const busy = await screen.findByRole('button', { name: 'Adding demo well detail…' })
    expect(busy).toBeDisabled()
    expect(screen.getByText(/Adding downhole records to the demo wells/)).toBeInTheDocument()
    await userEvent.click(busy)

    expect(await screen.findByText('The demo wells now have downhole records.')).toBeInTheDocument()
    expect(await screen.findByRole('link', { name: 'Open Mesa Verde Unit # 9 on its Strings tab' })).toHaveAttribute('href', '/wells/w-9/strings')
    expect(screen.queryByRole('button', { name: /Add demo well detail/ })).not.toBeInTheDocument()
    expect(calls).toBe(1)
  })

  it('links to the well list instead when the showcase well is gone', async () => {
    statusReturns(false, 300, true)
    server.use(http.post('*/api/app/demo-data/detail', () => new HttpResponse(null, { status: 204 })))
    renderWithProviders(<DemoDataPage />, granted)

    await userEvent.click(await screen.findByRole('button', { name: 'Add demo well detail' }))

    expect(await screen.findByRole('link', { name: 'Open the well list' })).toHaveAttribute('href', '/wells')
  })

  it('shows the refusal when the detail was already added', async () => {
    statusReturns(false, 300, true)
    server.use(
      http.post('*/api/app/demo-data/detail', () =>
        HttpResponse.json(
          { error: { code: 'WellStrap:DemoData:DetailAlreadyLoaded', message: 'The demo wells already have downhole records.' } },
          { status: 403 },
        ),
      ),
    )
    renderWithProviders(<DemoDataPage />, granted)

    await userEvent.click(await screen.findByRole('button', { name: 'Add demo well detail' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('The demo wells already have downhole records.')
  })

  it('offers "Add demo gauging" when the tenant has demo batteries without it', async () => {
    statusReturns(false, 300, false, true)
    renderWithProviders(<DemoDataPage />, granted)

    expect(await screen.findByRole('button', { name: 'Add demo gauging' })).toBeEnabled()
    expect(screen.getByText(/Only the demo batteries are touched/)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Add demo well detail' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Load demo data/ })).not.toBeInTheDocument()
  })

  it('offers both additions to a tenant loaded before either existed', async () => {
    statusReturns(false, 300, true, true)
    renderWithProviders(<DemoDataPage />, granted)

    expect(await screen.findByRole('button', { name: 'Add demo gauging' })).toBeEnabled()
    expect(screen.getByRole('button', { name: 'Add demo well detail' })).toBeEnabled()
  })

  it('shows progress and then links to the gauging list', async () => {
    statusReturns(false, 300, false, true)
    let calls = 0
    server.use(
      http.post('*/api/app/demo-data/gauging', async () => {
        calls++
        await delay(200)
        statusReturns(false, 300, false, false)
        return new HttpResponse(null, { status: 204 })
      }),
    )
    renderWithProviders(<DemoDataPage />, granted)

    await userEvent.click(await screen.findByRole('button', { name: 'Add demo gauging' }))
    expect(await screen.findByRole('button', { name: 'Adding demo gauging…' })).toBeDisabled()
    expect(screen.getByText(/Adding tanks, meters and entries to the demo batteries/)).toBeInTheDocument()

    expect(await screen.findByText('The demo batteries now have tanks, meters and ninety days of gauging.')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Open the gauging list' })).toHaveAttribute('href', '/gauging')
    expect(screen.queryByRole('button', { name: /Add demo gauging|Adding demo gauging/ })).not.toBeInTheDocument()
    expect(calls).toBe(1)
  })

  it('offers "Add demo tests and injection" when the demo wells have none, shows progress and then links to both sheets', async () => {
    statusReturns(false, 300, false, false, true)
    let calls = 0
    server.use(
      http.post('*/api/app/demo-data/tests', async () => {
        calls++
        await delay(200)
        statusReturns(false, 300)
        return new HttpResponse(null, { status: 204 })
      }),
    )
    renderWithProviders(<DemoDataPage />, granted)

    await userEvent.click(await screen.findByRole('button', { name: 'Add demo tests and injection' }))
    expect(screen.getByText(/Only the demo wells are touched/)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Add demo gauging' })).not.toBeInTheDocument()
    expect(await screen.findByRole('button', { name: 'Adding demo tests and injection…' })).toBeDisabled()
    expect(screen.getByText(/Adding a year of well tests and ninety days of injection readings/)).toBeInTheDocument()

    expect(await screen.findByText('The demo wells now have a year of well tests and ninety days of injection readings.')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Open well tests' })).toHaveAttribute('href', '/gauging/tests')
    expect(screen.getByRole('link', { name: 'Open the injection sheet' })).toHaveAttribute('href', '/gauging/injection')
    expect(screen.queryByRole('button', { name: /demo tests and injection/ })).not.toBeInTheDocument()
    expect(calls).toBe(1)
  })

  it('shows the refusal when tests were already added', async () => {
    statusReturns(false, 300, false, false, true)
    server.use(
      http.post('*/api/app/demo-data/tests', () =>
        HttpResponse.json(
          { error: { code: 'WellStrap:DemoData:TestsAlreadyLoaded', message: 'The demo wells already have well tests or injection readings.' } },
          { status: 403 },
        ),
      ),
    )
    renderWithProviders(<DemoDataPage />, granted)

    await userEvent.click(await screen.findByRole('button', { name: 'Add demo tests and injection' }))
    expect(await screen.findByText('The demo wells already have well tests or injection readings.')).toBeInTheDocument()
  })

  it('offers "Add demo surveys" once the demo wells have their detail, shows progress and then says where to look', async () => {
    server.use(http.get('*/api/app/demo-data/status', () => HttpResponse.json({ canLoad: false, wellCount: 300, canAddDetail: false, canAddSurveys: true })))
    let calls = 0
    server.use(
      http.post('*/api/app/demo-data/surveys', async () => {
        calls++
        await delay(200)
        statusReturns(false, 300)
        return new HttpResponse(null, { status: 204 })
      }),
    )
    renderWithProviders(<DemoDataPage />, granted)

    await userEvent.click(await screen.findByRole('button', { name: 'Add demo surveys' }))
    expect(screen.getByText(/loaded before wells had directional surveys/)).toBeInTheDocument()
    expect(await screen.findByRole('button', { name: 'Adding demo surveys…' })).toBeDisabled()

    expect(await screen.findByText(/A few demo wells now have directional surveys/)).toHaveTextContent('Mesa Verde Unit # 2H')
    expect(screen.getByRole('link', { name: 'Open the well list' })).toHaveAttribute('href', '/wells')
    expect(screen.queryByRole('button', { name: /demo surveys/ })).not.toBeInTheDocument()
    expect(calls).toBe(1)
  })

  it('does not offer surveys while the well detail is still to be added, since surveys hang on wellbores', async () => {
    server.use(http.get('*/api/app/demo-data/status', () => HttpResponse.json({ canLoad: false, wellCount: 300, canAddDetail: true, canAddSurveys: true })))
    renderWithProviders(<DemoDataPage />, granted)

    expect(await screen.findByRole('button', { name: 'Add demo well detail' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Add demo surveys' })).not.toBeInTheDocument()
  })

  it('shows the refusal when surveys were already added', async () => {
    server.use(http.get('*/api/app/demo-data/status', () => HttpResponse.json({ canLoad: false, wellCount: 300, canAddDetail: false, canAddSurveys: true })))
    server.use(
      http.post('*/api/app/demo-data/surveys', () =>
        HttpResponse.json({ error: { code: 'WellStrap:DemoData:SurveysAlreadyLoaded', message: 'The demo wells already have surveys.' } }, { status: 403 }),
      ),
    )
    renderWithProviders(<DemoDataPage />, granted)

    await userEvent.click(await screen.findByRole('button', { name: 'Add demo surveys' }))
    expect(await screen.findByText('The demo wells already have surveys.')).toBeInTheDocument()
  })

  it('offers "Add demo allocations" when production was gauged before it was shared among wells, then links to Production', async () => {
    statusReturns(false, 300, false, false, false, true)
    let calls = 0
    server.use(
      http.post('*/api/app/demo-data/allocations', async () => {
        calls++
        await delay(200)
        statusReturns(false, 300)
        return new HttpResponse(null, { status: 204 })
      }),
    )
    renderWithProviders(<DemoDataPage />, { grantedPolicies: { 'WellStrap.DemoData': true, 'WellStrap.Production': true } })

    await userEvent.click(await screen.findByRole('button', { name: 'Add demo allocations' }))
    expect(screen.getByText(/Nothing that was entered is changed/)).toBeInTheDocument()
    expect(await screen.findByRole('button', { name: 'Adding demo allocations…' })).toBeDisabled()
    expect(screen.getByText(/Sharing each gauged day's production among the wells/)).toBeInTheDocument()

    expect(await screen.findByText("Every gauged day's production is now shared among the wells.")).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Open Production' })).toHaveAttribute('href', '/production')
    expect(screen.queryByRole('button', { name: /demo allocations/ })).not.toBeInTheDocument()
    expect(calls).toBe(1)
  })

  it('does not offer allocations while tests are still to be added, since tests come first', async () => {
    statusReturns(false, 300, false, false, true, true)
    renderWithProviders(<DemoDataPage />, granted)

    expect(await screen.findByRole('button', { name: 'Add demo tests and injection' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Add demo allocations' })).not.toBeInTheDocument()
  })

  it('shows the refusal when allocations were already added', async () => {
    statusReturns(false, 300, false, false, false, true)
    server.use(
      http.post('*/api/app/demo-data/allocations', () =>
        HttpResponse.json(
          { error: { code: 'WellStrap:DemoData:AllocationsAlreadyLoaded', message: 'Production has already been shared among the wells.' } },
          { status: 403 },
        ),
      ),
    )
    renderWithProviders(<DemoDataPage />, granted)

    await userEvent.click(await screen.findByRole('button', { name: 'Add demo allocations' }))
    expect(await screen.findByText('Production has already been shared among the wells.')).toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Open Production' })).not.toBeInTheDocument()
  })

  it('shows the refusal when gauging was already added', async () => {
    statusReturns(false, 300, false, true)
    server.use(
      http.post('*/api/app/demo-data/gauging', () =>
        HttpResponse.json(
          { error: { code: 'WellStrap:DemoData:GaugingAlreadyLoaded', message: 'The demo batteries already have tanks, meters or entries.' } },
          { status: 403 },
        ),
      ),
    )
    renderWithProviders(<DemoDataPage />, granted)

    await userEvent.click(await screen.findByRole('button', { name: 'Add demo gauging' }))
    expect(await screen.findByRole('alert')).toHaveTextContent('The demo batteries already have tanks, meters or entries.')
  })
  it('offers "Add demo events", shows progress and then says where to look', async () => {
    server.use(http.get('*/api/app/demo-data/status', () => HttpResponse.json({ canLoad: false, wellCount: 300, canAddEvents: true })))
    let calls = 0
    server.use(
      http.post('*/api/app/demo-data/events', async () => {
        calls++
        await delay(200)
        statusReturns(false, 300)
        return new HttpResponse(null, { status: 204 })
      }),
    )
    renderWithProviders(<DemoDataPage />, granted)

    await userEvent.click(await screen.findByRole('button', { name: 'Add demo events' }))
    expect(screen.getByText(/loaded before wells had events/)).toBeInTheDocument()
    expect(await screen.findByRole('button', { name: 'Adding demo events…' })).toBeDisabled()

    expect(await screen.findByText(/The demo wells now have two years of events/)).toHaveTextContent('six wells are down now')
    expect(screen.getByRole('link', { name: 'Open Events' })).toHaveAttribute('href', '/events')
    expect(screen.queryByRole('button', { name: /demo events/ })).not.toBeInTheDocument()
    expect(calls).toBe(1)
  })

  it('offers "Add demo partners and targets" to a tenant loaded before wells had them, once', async () => {
    server.use(http.get('*/api/app/demo-data/status', () => HttpResponse.json({ canLoad: false, wellCount: 300, canAddPartners: true })))
    let calls = 0
    server.use(
      http.post('*/api/app/demo-data/partners', async () => {
        calls++
        await delay(200)
        statusReturns(false, 300)
        return new HttpResponse(null, { status: 204 })
      }),
    )
    renderWithProviders(<DemoDataPage />, granted)

    await userEvent.click(await screen.findByRole('button', { name: 'Add demo partners and targets' }))
    expect(await screen.findByRole('button', { name: 'Adding demo partners and targets…' })).toBeDisabled()
    expect(await screen.findByText(/Every demo well now lists its partners/)).toHaveTextContent('two wells add up to more than 100%')
    expect(screen.getByRole('link', { name: 'Open production against target' })).toHaveAttribute('href', '/reports/production-against-target')
    expect(screen.queryByRole('button', { name: /demo partners/ })).not.toBeInTheDocument()
    expect(calls).toBe(1)
  })

  it('shows the refusal when partners were already added', async () => {
    server.use(
      http.get('*/api/app/demo-data/status', () => HttpResponse.json({ canLoad: false, wellCount: 300, canAddPartners: true })),
      http.post('*/api/app/demo-data/partners', () =>
        HttpResponse.json({ error: { code: 'WellStrap:DemoData:PartnersAlreadyLoaded', message: 'The demo wells already have partners or targets.' } }, { status: 403 }),
      ),
    )
    renderWithProviders(<DemoDataPage />, granted)
    await userEvent.click(await screen.findByRole('button', { name: 'Add demo partners and targets' }))
    expect(await screen.findByText('The demo wells already have partners or targets.')).toBeInTheDocument()
  })

  it('offers "Add demo drilling jobs" to a tenant loaded before wells had them, once, and shows a refusal', async () => {
    server.use(http.get('*/api/app/demo-data/status', () => HttpResponse.json({ canLoad: false, wellCount: 300, canAddDrilling: true })))
    let calls = 0
    server.use(
      http.post('*/api/app/demo-data/drilling', async () => {
        calls++
        if (calls === 1) {
          return HttpResponse.json({ error: { code: 'WellStrap:DemoData:DrillingAlreadyLoaded', message: 'The demo wells already have a drilling job.' } }, { status: 403 })
        }

        await delay(200)
        statusReturns(false, 300)
        return new HttpResponse(null, { status: 204 })
      }),
    )
    renderWithProviders(<DemoDataPage />, granted)

    await userEvent.click(await screen.findByRole('button', { name: 'Add demo drilling jobs' }))
    expect(await screen.findByText('The demo wells already have a drilling job.')).toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: 'Add demo drilling jobs' }))
    expect(await screen.findByRole('button', { name: 'Adding demo drilling jobs…' })).toBeDisabled()
    expect(await screen.findByText(/Two demo wells now have a drilling job/)).toHaveTextContent('Events tab')
    expect(screen.getByRole('link', { name: 'Open the drilling days report' })).toHaveAttribute('href', '/reports/drilling-days')
    expect(screen.queryByRole('button', { name: /demo drilling/ })).not.toBeInTheDocument()
    expect(calls).toBe(2)
  })

  it('offers "Add demo pumping units" while no demo well has one, then links to the report', async () => {
    server.use(http.get('*/api/app/demo-data/status', () => HttpResponse.json({ canLoad: false, wellCount: 300, canAddPumpingUnits: true })))
    let calls = 0
    server.use(
      http.post('*/api/app/demo-data/pumping-units', async () => {
        calls++
        await delay(200)
        statusReturns(false, 300)
        return new HttpResponse(null, { status: 204 })
      }),
    )
    renderWithProviders(<DemoDataPage />, granted)

    await userEvent.click(await screen.findByRole('button', { name: 'Add demo pumping units' }))
    expect(await screen.findByRole('button', { name: 'Adding demo pumping units…' })).toBeDisabled()

    expect(await screen.findByText(/Every third demo well now has a pumping unit and motor/)).toHaveTextContent('inspections')
    expect(screen.getByRole('link', { name: 'Open the pumping units report' })).toHaveAttribute('href', '/reports/pumping-units')
    expect(screen.queryByRole('button', { name: /demo pumping units/ })).not.toBeInTheDocument()
    expect(calls).toBe(1)
  })

  it('offers "Add demo regulatory setup" while a demo lease has no district, then links to the regulatory month', async () => {
    server.use(http.get('*/api/app/demo-data/status', () => HttpResponse.json({ canLoad: false, wellCount: 300, canAddRegulatory: true })))
    let calls = 0
    server.use(
      http.post('*/api/app/demo-data/regulatory', async () => {
        calls++
        await delay(200)
        statusReturns(false, 300)
        return new HttpResponse(null, { status: 204 })
      }),
    )
    renderWithProviders(<DemoDataPage />, granted)

    await userEvent.click(await screen.findByRole('button', { name: 'Add demo regulatory setup' }))
    expect(screen.getByText(/Nothing you have set yourself is changed/)).toBeInTheDocument()
    expect(await screen.findByRole('button', { name: 'Adding demo regulatory setup…' })).toBeDisabled()

    expect(await screen.findByText(/The demo wells are ready for the monthly regulatory statement/)).toHaveTextContent('disposition codes')
    expect(screen.getByRole('link', { name: 'Open the regulatory month' })).toHaveAttribute('href', '/reports/regulatory')
    expect(screen.queryByRole('button', { name: /demo regulatory/ })).not.toBeInTheDocument()
    expect(calls).toBe(1)
  })

  it('offers "Add demo job costs" once the events are there, and then says where to look', async () => {
    server.use(http.get('*/api/app/demo-data/status', () => HttpResponse.json({ canLoad: false, wellCount: 300, canAddCosts: true })))
    let calls = 0
    server.use(
      http.post('*/api/app/demo-data/costs', async () => {
        calls++
        await delay(200)
        statusReturns(false, 300)
        return new HttpResponse(null, { status: 204 })
      }),
    )
    renderWithProviders(<DemoDataPage />, granted)

    await userEvent.click(await screen.findByRole('button', { name: 'Add demo job costs' }))
    expect(screen.getByText(/loaded before jobs had costs/)).toBeInTheDocument()
    expect(await screen.findByRole('button', { name: 'Adding demo job costs…' })).toBeDisabled()

    expect(await screen.findByText(/The demo rig jobs now have costs/)).toHaveTextContent('two of them overspent')
    expect(screen.getByRole('link', { name: 'Open the job cost summary' })).toHaveAttribute('href', '/reports/job-cost-summary')
    expect(screen.queryByRole('button', { name: /demo job costs/ })).not.toBeInTheDocument()
    expect(calls).toBe(1)
  })

  it('does not offer job costs while the events are still to be added, and shows a refusal', async () => {
    server.use(http.get('*/api/app/demo-data/status', () => HttpResponse.json({ canLoad: false, wellCount: 300, canAddEvents: true, canAddCosts: false })))
    const first = renderWithProviders(<DemoDataPage />, granted)
    await screen.findByRole('button', { name: 'Add demo events' })
    expect(screen.queryByRole('button', { name: 'Add demo job costs' })).not.toBeInTheDocument()
    first.unmount()

    server.use(
      http.get('*/api/app/demo-data/status', () => HttpResponse.json({ canLoad: false, wellCount: 300, canAddCosts: true })),
      http.post('*/api/app/demo-data/costs', () =>
        HttpResponse.json({ error: { code: 'WellStrap:DemoData:CostsAlreadyLoaded', message: 'The demo wells already have job costs.' } }, { status: 403 }),
      ),
    )
    renderWithProviders(<DemoDataPage />, granted)
    await userEvent.click(await screen.findByRole('button', { name: 'Add demo job costs' }))
    expect(await screen.findByText('The demo wells already have job costs.')).toBeInTheDocument()
  })

  it('shows the refusal when events were already added', async () => {
    server.use(
      http.get('*/api/app/demo-data/status', () => HttpResponse.json({ canLoad: false, wellCount: 300, canAddEvents: true })),
      http.post('*/api/app/demo-data/events', () =>
        HttpResponse.json({ error: { code: 'WellStrap:DemoData:EventsAlreadyLoaded', message: 'The demo wells already have events.' } }, { status: 403 }),
      ),
    )
    renderWithProviders(<DemoDataPage />, granted)

    await userEvent.click(await screen.findByRole('button', { name: 'Add demo events' }))
    expect(await screen.findByText('The demo wells already have events.')).toBeInTheDocument()
  })
})
