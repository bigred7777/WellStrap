import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { refusal, wellTest } from './entryTestData'
import { gaugingGranted, viewOnly } from './testData'
import type { SaveTestSheet, TestSheet, TestSheetRow } from './testsApi'
import { TestSheetPage } from './TestSheetPage'

const row = (n: number, overrides: Partial<TestSheetRow> = {}): TestSheetRow => ({
  completionId: `comp-${n}`,
  wellId: `well-${n}`,
  name: `Mesa Verde Unit ${n}`,
  liftTypeName: 'Rod pump',
  lastDate: '2026-11-09',
  lastOilRate: 4.2,
  lastWaterRate: 12,
  lastGasRate: 9,
  test: null,
  ...overrides,
})

/** The mockup's battery: three wells, the second with a test by volumes already saved, the third never tested. */
const sheet = (overrides: Partial<TestSheet> = {}): TestSheet => ({
  batteryId: 'bat-1',
  batteryName: 'Mesa Verde Central',
  routeName: 'North route',
  date: '2026-12-08',
  isClosed: false,
  closedThrough: null,
  canChange: true,
  version: 'v1',
  rows: [
    row(1),
    row(2, {
      name: 'Mesa Verde Unit 2H',
      liftTypeName: 'Gas lift',
      test: wellTest('2026-12-08', {
        completionId: 'comp-2', testHours: 6, oilVolume: 4.5, waterVolume: 1.6, gasVolume: 40, gasInjected: 25, oilRate: 18, waterRate: 6.4, gasRate: 60,
        tubingPressure: 310, casingPressure: 880, linePressure: 62,
      }),
    }),
    row(6, { lastDate: null, lastOilRate: null, lastWaterRate: null, lastGasRate: null }),
  ],
  ...overrides,
})

const at = (date = '2026-12-08') => ({ route: `/gauging/tests/bat-1/${date}` })
const cell = (name: string) => screen.getByRole('textbox', { name })

/** Answers the sheet, and records saves, answering each with `after` (or as `respond` says). */
function answer(data: TestSheet = sheet(), after: TestSheet = data, respond?: () => Response | undefined) {
  const state = { reads: 0, saves: [] as SaveTestSheet[], data }
  server.use(
    http.get('*/api/app/well-tests/bat-1/sheet', ({ request }) => {
      state.reads++
      return HttpResponse.json({ ...state.data, date: new URL(request.url).searchParams.get('Date') })
    }),
    http.post('*/api/app/well-tests/bat-1/save-sheet', async ({ request }) => {
      state.saves.push((await request.json()) as SaveTestSheet)
      return respond?.() ?? HttpResponse.json(after)
    }),
  )
  return state
}

describe('TestSheetPage', () => {
  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['Date'] })
    vi.setSystemTime(new Date('2026-12-08T15:00:00Z'))
  })
  afterEach(() => vi.useRealTimers())

  it('lists the wells with their last test and the day’s test as it was typed', async () => {
    answer()
    renderWithProviders(<TestSheetPage />, { ...gaugingGranted, ...at() })

    expect(await screen.findByRole('heading', { name: 'Mesa Verde Central · well tests' })).toBeInTheDocument()
    expect(screen.getByText('Tuesday, December 8, 2026 · North route · 3 wells')).toBeInTheDocument()
    const rows = within(screen.getByRole('region', { name: 'Well tests' })).getAllByRole('row').slice(1)
    expect(rows.map((x) => within(x).getByRole('rowheader').textContent)).toEqual(['Mesa Verde Unit 1Rod pump', 'Mesa Verde Unit 2HGas lift', 'Mesa Verde Unit 6Rod pump'])
    expect(within(rows[0]).getAllByRole('cell')[0]).toHaveTextContent('Nov 94.20 / 12.00 / 9')
    expect(within(rows[2]).getAllByRole('cell')[0]).toHaveTextContent('never tested')
    // Someone who gauges but may not open wells gets the name without a link to follow.
    expect(within(rows[0]).queryByRole('link', { name: 'Mesa Verde Unit 1' })).not.toBeInTheDocument()

    // The saved test shows its volumes, with the rates they work out to underneath.
    expect(cell('Mesa Verde Unit 2H hours')).toHaveValue('6')
    expect(cell('Mesa Verde Unit 2H oil')).toHaveValue('4.5')
    expect(within(rows[1]).getByText('bbl · 18.00 bbl/d')).toBeInTheDocument()
    expect(within(rows[1]).getByText('bbl · 6.40 bbl/d')).toBeInTheDocument()
    expect(within(rows[1]).getByText('MCF · 60.00 MCF/d net')).toBeInTheDocument()
    expect(screen.getByRole('checkbox', { name: 'Mesa Verde Unit 2H use for allocation' })).toBeChecked()
    expect(cell('Mesa Verde Unit 1 oil')).toHaveValue('')
    expect(screen.getByRole('status')).toHaveTextContent('Nothing to save.')
    expect(screen.getByRole('button', { name: 'Save' })).toBeDisabled()
    expect(screen.getByRole('link', { name: 'Tank gauges' })).toHaveAttribute('href', '/gauging/bat-1/2026-12-08')
  })

  it('links each well to its Tests tab for those who may open wells', async () => {
    answer()
    renderWithProviders(<TestSheetPage />, { grantedPolicies: { ...gaugingGranted.grantedPolicies, 'WellStrap.Wells': true }, ...at() })
    expect(await screen.findByRole('link', { name: 'Mesa Verde Unit 1' })).toHaveAttribute('href', '/wells/well-1/tests')
  })

  it('names a well outside the user\'s access without a link', async () => {
    answer(sheet({ rows: [row(1), row(2, { name: 'Juniper Flat 3', wellId: null })] }))
    renderWithProviders(<TestSheetPage />, { grantedPolicies: { ...gaugingGranted.grantedPolicies, 'WellStrap.Wells': true }, ...at() })
    expect(await screen.findByRole('link', { name: 'Mesa Verde Unit 1' })).toBeInTheDocument()
    expect(screen.getByRole('rowheader', { name: /Juniper Flat 3/ })).toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Juniper Flat 3' })).not.toBeInTheDocument()
  })

  it('takes rates as typed, and with hours shows the rates the volumes work out to', async () => {
    answer()
    renderWithProviders(<TestSheetPage />, { ...gaugingGranted, ...at() })
    await screen.findByRole('heading', { name: 'Mesa Verde Central · well tests' })
    const first = within(screen.getByRole('region', { name: 'Well tests' })).getAllByRole('row')[1]

    await userEvent.type(cell('Mesa Verde Unit 1 oil'), '4.1')
    await userEvent.type(cell('Mesa Verde Unit 1 gas'), '9')
    expect(within(first).getByText('bbl/d')).toBeInTheDocument()
    expect(within(first).getByText('MCF/d')).toBeInTheDocument()

    await userEvent.type(cell('Mesa Verde Unit 1 hours'), '12')
    expect(within(first).getByText('bbl · 8.20 bbl/d')).toBeInTheDocument()
    expect(within(first).getByText('MCF · 18.00 MCF/d')).toBeInTheDocument()
    await userEvent.type(cell('Mesa Verde Unit 1 gas injected'), '4')
    expect(within(first).getByText('MCF · 10.00 MCF/d net')).toBeInTheDocument()
    expect(cell('Mesa Verde Unit 1 oil')).toHaveAttribute('data-changed', 'true')
    expect(screen.getByRole('status')).toHaveTextContent('1 test not saved')
  })

  it('says beside the cell what stands in the way of a save', async () => {
    answer()
    renderWithProviders(<TestSheetPage />, { ...gaugingGranted, ...at() })
    await screen.findByRole('heading', { name: 'Mesa Verde Central · well tests' })

    await userEvent.type(cell('Mesa Verde Unit 1 hours'), '30')
    const hours = cell('Mesa Verde Unit 1 hours')
    expect(hours).toHaveAttribute('aria-invalid', 'true')
    expect(within(hours.parentElement!).getByRole('alert')).toHaveTextContent('With hours, type what was measured, or clear the hours.')
    await userEvent.type(cell('Mesa Verde Unit 6 oil'), '3')
    expect(screen.getByRole('status')).toHaveTextContent('2 tests not saved · 1 cell to fix')
    expect(screen.getByRole('button', { name: 'Save' })).toBeDisabled()

    await userEvent.type(cell('Mesa Verde Unit 1 oil'), '10')
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Save' })).toBeEnabled()
  })

  it('saves only the rows that changed and shows what the server sends back', async () => {
    const after = sheet({
      version: 'v2',
      rows: [row(1, { test: wellTest('2026-12-08', { oilRate: 4.1, waterRate: 12.5, gasRate: 9, useForAllocation: false, comments: 'Pump worn', tubingPressure: 45, casingPressure: null, linePressure: null, choke: null }) }), sheet().rows[1], sheet().rows[2]],
    })
    const state = answer(sheet(), after)
    renderWithProviders(<TestSheetPage />, { ...gaugingGranted, ...at() })
    await screen.findByRole('heading', { name: 'Mesa Verde Central · well tests' })

    await userEvent.type(cell('Mesa Verde Unit 1 oil'), '4.1')
    await userEvent.type(cell('Mesa Verde Unit 1 water'), '12.5')
    await userEvent.type(cell('Mesa Verde Unit 1 gas'), '9')
    await userEvent.type(cell('Mesa Verde Unit 1 tubing psi'), '45')
    await userEvent.click(screen.getByRole('checkbox', { name: 'Mesa Verde Unit 1 use for allocation' }))
    await userEvent.type(cell('Mesa Verde Unit 1 comment'), 'Pump worn')
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(screen.getByRole('status')).toHaveTextContent('Saved.'))
    expect(state.saves).toEqual([
      {
        date: '2026-12-08',
        version: 'v1',
        rows: [
          {
            completionId: 'comp-1', testHours: null, oil: 4.1, water: 12.5, gas: 9, gasInjected: null, useForAllocation: false, tubingPressure: 45,
            casingPressure: null, linePressure: null, choke: null, strokesPerMinute: null, strokeLength: null, comments: 'Pump worn',
          },
        ],
      },
    ])
    expect(cell('Mesa Verde Unit 1 oil')).not.toHaveAttribute('data-changed')
    expect(screen.getByRole('checkbox', { name: 'Mesa Verde Unit 1 use for allocation' })).not.toBeChecked()
    expect(state.reads).toBe(1)
  })

  it('removes a test with Clear, and can discard what was typed', async () => {
    const state = answer()
    renderWithProviders(<TestSheetPage />, { ...gaugingGranted, ...at() })
    await screen.findByRole('heading', { name: 'Mesa Verde Central · well tests' })

    // Only rows with something in them can be cleared.
    expect(screen.queryByRole('button', { name: 'Clear Mesa Verde Unit 1' })).not.toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Clear Mesa Verde Unit 2H' }))
    expect(cell('Mesa Verde Unit 2H hours')).toHaveValue('')
    expect(screen.getByText('This test will be removed.')).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Discard changes' }))
    expect(cell('Mesa Verde Unit 2H hours')).toHaveValue('6')
    expect(screen.getByRole('status')).toHaveTextContent('Nothing to save.')

    await userEvent.click(screen.getByRole('button', { name: 'Clear Mesa Verde Unit 2H' }))
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(state.saves).toHaveLength(1))
    expect(state.saves[0].rows).toEqual([{ completionId: 'comp-2', remove: true }])
  })

  it('shows a refusal from the server and keeps what was typed', async () => {
    answer(sheet(), sheet(), () => refusal('WellStrap:Gauging:OutOfRange', 'Oil is outside what can be recorded.'))
    renderWithProviders(<TestSheetPage />, { ...gaugingGranted, ...at() })
    await screen.findByRole('heading', { name: 'Mesa Verde Central · well tests' })

    await userEvent.type(cell('Mesa Verde Unit 1 oil'), '99999999999')
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))
    expect(await screen.findByText('Oil is outside what can be recorded.')).toBeInTheDocument()
    expect(cell('Mesa Verde Unit 1 oil')).toHaveValue('99999999999')
    // Typing again clears the refusal.
    await userEvent.type(cell('Mesa Verde Unit 1 oil'), '{backspace}')
    expect(screen.queryByText('Oil is outside what can be recorded.')).not.toBeInTheDocument()
  })

  it('says the sheet changed underneath and offers to reload, keeping what was typed', async () => {
    const state = answer(sheet(), sheet(), () => refusal('WellStrap:Gauging:SheetChanged', 'Someone else saved this sheet.'))
    renderWithProviders(<TestSheetPage />, { ...gaugingGranted, ...at() })
    await screen.findByRole('heading', { name: 'Mesa Verde Central · well tests' })

    await userEvent.type(cell('Mesa Verde Unit 1 oil'), '4')
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))
    const dialog = await screen.findByRole('dialog', { name: 'This sheet was changed by someone else' })
    expect(dialog).toHaveTextContent('Someone saved Mesa Verde Central well tests for Dec 8 while you were typing.')

    // Someone tested well 6 meanwhile.
    state.data = sheet({ version: 'v2', rows: [sheet().rows[0], sheet().rows[1], row(6, { test: wellTest('2026-12-08', { completionId: 'comp-6', oilRate: 7 }) })] })
    await userEvent.click(within(dialog).getByRole('button', { name: 'Reload the sheet' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(cell('Mesa Verde Unit 6 oil')).toHaveValue('7')
    expect(cell('Mesa Verde Unit 1 oil')).toHaveValue('4')
    expect(screen.getByRole('status')).toHaveTextContent('1 test not saved')
  })

  it('is read-only on a closed day and says through when', async () => {
    answer(sheet({ isClosed: true, closedThrough: '2026-12-08', canChange: false }))
    renderWithProviders(<TestSheetPage />, { ...gaugingGranted, ...at() })

    expect(await screen.findByText(/Mesa Verde Central is closed through Dec 8, 2026\. This day can be read but not changed\./)).toBeInTheDocument()
    expect(cell('Mesa Verde Unit 2H oil')).toHaveAttribute('readonly')
    expect(screen.getByRole('checkbox', { name: 'Mesa Verde Unit 2H use for allocation' })).toBeDisabled()
    expect(screen.queryByRole('button', { name: 'Save' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Clear/ })).not.toBeInTheDocument()
  })

  it('says so when the sheet can be read but not changed', async () => {
    answer(sheet({ canChange: false }))
    renderWithProviders(<TestSheetPage />, { ...viewOnly, ...at() })
    expect(await screen.findByText('You can read this sheet but not change it.')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Save' })).not.toBeInTheDocument()
  })

  it('asks before leaving with unsaved changes', async () => {
    const state = answer()
    const { router } = renderWithProviders(<TestSheetPage />, { ...gaugingGranted, ...at() })
    await screen.findByRole('heading', { name: 'Mesa Verde Central · well tests' })

    await userEvent.type(cell('Mesa Verde Unit 1 oil'), '4')
    await userEvent.click(screen.getByRole('link', { name: '← Well tests' }))
    let dialog = await screen.findByRole('dialog', { name: 'Leave without saving?' })
    expect(within(dialog).getByText('Mesa Verde Central well tests for Dec 8 has 1 change that is not saved.')).toBeInTheDocument()
    await userEvent.click(within(dialog).getByRole('button', { name: 'Stay' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(router.state.location.pathname).toBe('/gauging/tests/bat-1/2026-12-08')
    expect(cell('Mesa Verde Unit 1 oil')).toHaveValue('4')

    await userEvent.click(screen.getByRole('link', { name: '← Well tests' }))
    dialog = await screen.findByRole('dialog', { name: 'Leave without saving?' })
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save and go' }))
    await waitFor(() => expect(router.state.location.pathname).toBe('/gauging/tests'))
    expect(state.saves).toHaveLength(1)
  })

  it('moves between days for the same battery, never past today, and does not ask when nothing was typed', async () => {
    answer()
    const { router } = renderWithProviders(<TestSheetPage />, { ...gaugingGranted, ...at() })
    await screen.findByRole('heading', { name: 'Mesa Verde Central · well tests' })

    expect(screen.getByRole('button', { name: 'Next day' })).toBeDisabled()
    await userEvent.click(screen.getByRole('button', { name: 'Previous day, Dec 7' }))
    await waitFor(() => expect(router.state.location.pathname).toBe('/gauging/tests/bat-1/2026-12-07'))
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  })

  it('does not open a day after today or something that is not a date', async () => {
    answer()
    const view = renderWithProviders(<TestSheetPage />, { ...gaugingGranted, ...at('2026-12-09') })
    expect(await screen.findByText(/A day after today has no tests yet\./)).toBeInTheDocument()
    expect(screen.getByRole('link', { name: "Open today's sheet" })).toHaveAttribute('href', '/gauging/tests/bat-1/2026-12-08')
    view.unmount()

    renderWithProviders(<TestSheetPage />, { ...gaugingGranted, ...at('soon') })
    expect(await screen.findByText(/That is not a date\./)).toBeInTheDocument()
  })

  it('says when no well flowed to the battery that day', async () => {
    answer(sheet({ rows: [] }))
    renderWithProviders(<TestSheetPage />, { ...gaugingGranted, ...at() })
    expect(await screen.findByText('No active producing well flowed to this battery on this day.')).toBeInTheDocument()
  })
})
