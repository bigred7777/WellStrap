import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { refusal } from './entryTestData'
import type { InjectionSheet, InjectionSheetRow, SaveInjectionSheet } from './injectionApi'
import { InjectionSheetPage } from './InjectionSheetPage'
import { gaugingGranted, viewOnly } from './testData'

const row = (name: string, overrides: Partial<InjectionSheetRow> = {}): InjectionSheetRow => ({
  completionId: `comp-${name.toLowerCase().replace(/\s+/g, '-')}`,
  wellId: `well-${name.toLowerCase().replace(/\s+/g, '-')}`,
  name,
  product: 1,
  routeId: 'route-n',
  routeName: 'North route',
  closedThrough: null,
  canChange: true,
  lastDate: '2026-12-07',
  lastReading: 96410,
  reading: null,
  adjustment: null,
  tubingPressure: null,
  casingPressure: null,
  comments: null,
  volume: null,
  isEstimated: false,
  ...overrides,
})

const south = { routeId: 'route-s', routeName: 'South route' }

/** The mockup's day: one meter read, a well with two meters, one not read since the 4th, one never read, and no route for the last. */
const sheet = (overrides: Partial<InjectionSheet> = {}): InjectionSheet => ({
  date: '2026-12-08',
  canEnter: true,
  version: 'v1',
  rows: [
    row('Mesa Verde Unit 14', { lastReading: 412880, reading: 413205, adjustment: 0, tubingPressure: 1180, casingPressure: 0, volume: 325 }),
    row('Mesa Verde Unit 19'),
    row('Mesa Verde Unit 19', { product: 3, lastReading: 20118 }),
    row('Cinder Draw 5', { lastDate: '2026-12-04', lastReading: 1204330 }),
    row('Coyote Wash 3', { ...south, lastReading: 88950 }),
    row('Sand Creek 11', { ...south, lastDate: null, lastReading: null }),
    row('Dry Fork 2', { routeId: null, routeName: null }),
  ],
  ...overrides,
})

const at = (search = '') => ({ route: `/gauging/injection${search}` })
const cell = (name: string) => screen.getByRole('textbox', { name })
const meterRow = (name: RegExp) => screen.getByRole('row', { name })

function answer(data: InjectionSheet = sheet(), after: InjectionSheet = data, respond?: () => Response | undefined) {
  const state = { reads: [] as string[], saves: [] as SaveInjectionSheet[], data }
  server.use(
    http.get('*/api/app/injection/sheet', ({ request }) => {
      const date = new URL(request.url).searchParams.get('Date')!
      state.reads.push(date)
      return HttpResponse.json({ ...state.data, date })
    }),
    http.post('*/api/app/injection/save-sheet', async ({ request }) => {
      state.saves.push((await request.json()) as SaveInjectionSheet)
      return respond?.() ?? HttpResponse.json(after)
    }),
  )
  return state
}

describe('InjectionSheetPage', () => {
  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['Date'] })
    vi.setSystemTime(new Date('2026-12-08T15:00:00Z'))
  })
  afterEach(() => vi.useRealTimers())

  it('lists every meter by route with its last reading and what the day got', async () => {
    const state = answer()
    renderWithProviders(<InjectionSheetPage />, { ...gaugingGranted, ...at() })

    const region = await screen.findByRole('region', { name: 'Injection readings' })
    expect(state.reads).toEqual(['2026-12-08'])
    expect(screen.getByText('Injection readings for today: Tuesday, December 8, 2026.')).toBeInTheDocument()
    const rows = within(region).getAllByRole('row')
    expect(within(rows[0]).getAllByRole('columnheader').map((x) => x.textContent)).toEqual([
      'Well', 'Injecting', 'Last reading', "Today's reading", 'Adjustment', 'Volume', 'Tbg psi', 'Csg psi', 'Comment',
    ])
    expect(rows.slice(1).map((x) => within(x).queryByRole('rowheader')?.textContent ?? x.textContent)).toEqual([
      'North route', 'Mesa Verde Unit 14', 'Mesa Verde Unit 19', 'Mesa Verde Unit 19', 'Cinder Draw 5', 'South route', 'Coyote Wash 3', 'Sand Creek 11',
      'No route', 'Dry Fork 2',
    ])
    const first = within(rows[2]).getAllByRole('cell')
    expect(first.slice(0, 2).map((x) => x.textContent)).toEqual(['Water', '412,880 on Dec 7'])
    expect(first[4]).toHaveTextContent('325.00 bbl')
    expect(cell('Mesa Verde Unit 14 Water reading')).toHaveValue('413205')
    expect(cell('Mesa Verde Unit 14 Water tubing psi')).toHaveValue('1180')
    expect(within(rows[4]).getAllByRole('cell')[0]).toHaveTextContent('CO2')
    expect(within(rows[8]).getAllByRole('cell')[1]).toHaveTextContent('none')
    expect(within(region).getByText('1 of 7 read')).toBeInTheDocument()
    // Someone who gauges but may not open wells gets the name without a link to follow.
    expect(within(rows[2]).queryByRole('link', { name: 'Mesa Verde Unit 14' })).not.toBeInTheDocument()
    expect(within(screen.getByRole('navigation', { name: 'Gauging views' })).getByRole('link', { name: 'Injection' })).toHaveAttribute('aria-current', 'page')
  })

  it('links each well to its Injection tab for those who may open wells', async () => {
    answer()
    renderWithProviders(<InjectionSheetPage />, { grantedPolicies: { ...gaugingGranted.grantedPolicies, 'WellStrap.Wells': true }, ...at() })
    expect(await screen.findByRole('link', { name: 'Mesa Verde Unit 14' })).toHaveAttribute('href', '/wells/well-mesa-verde-unit-14/injection')
    expect(screen.getByText(/To add another product to a well, use the Injection tab on the well\./)).toBeInTheDocument()
  })

  it('filters by route and by name, keeping what was typed', async () => {
    answer()
    const { router } = renderWithProviders(<InjectionSheetPage />, { ...gaugingGranted, ...at() })
    const region = await screen.findByRole('region', { name: 'Injection readings' })
    const names = () => within(region).getAllByRole('rowheader').map((x) => x.textContent)

    await userEvent.type(cell('Coyote Wash 3 Water reading'), '89200')
    expect(within(screen.getByLabelText('Route')).getAllByRole('option').map((x) => x.textContent)).toEqual(['All routes', 'North route', 'South route', 'No route'])
    await userEvent.selectOptions(screen.getByLabelText('Route'), 'South route')
    await waitFor(() => expect(names()).toEqual(['Coyote Wash 3', 'Sand Creek 11']))
    expect(router.state.location.search).toEqual({ route: 'route-s' })
    // Choosing a route is not leaving: nothing asks, and the typing is still there.
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(cell('Coyote Wash 3 Water reading')).toHaveValue('89200')
    expect(within(region).getByText('1 of 2 read')).toBeInTheDocument()

    await userEvent.selectOptions(screen.getByLabelText('Route'), 'All routes')
    await userEvent.type(screen.getByLabelText('Find a well'), 'mesa')
    await waitFor(() => expect(names()).toEqual(['Mesa Verde Unit 14', 'Mesa Verde Unit 19', 'Mesa Verde Unit 19']))
    await userEvent.clear(screen.getByLabelText('Find a well'))
    await userEvent.type(screen.getByLabelText('Find a well'), 'zzz')
    expect(await screen.findByText('No well matches.')).toBeInTheDocument()
  })

  it('works out the volume as a reading is typed: a day, a share of a gap, a first reading', async () => {
    answer()
    renderWithProviders(<InjectionSheetPage />, { ...gaugingGranted, ...at() })
    await screen.findByRole('region', { name: 'Injection readings' })

    await userEvent.type(cell('Mesa Verde Unit 19 Water reading'), '96,702')
    expect(within(meterRow(/Mesa Verde Unit 19 Water/)).getByText('292.00 bbl')).toBeInTheDocument()
    await userEvent.type(cell('Mesa Verde Unit 19 CO2 reading'), '20530')
    expect(within(meterRow(/Mesa Verde Unit 19 CO2/)).getByText('412 MCF')).toBeInTheDocument()

    // Not read since the 4th: four days share it, and the day's figure is an estimate.
    await userEvent.type(cell('Cinder Draw 5 Water reading'), '1205530')
    const gap = meterRow(/Cinder Draw 5/)
    expect(within(gap).getByText('300.00 bbl')).toBeInTheDocument()
    expect(within(gap).getByText('est.')).toBeInTheDocument()
    expect(within(gap).getByText('1,200.00 bbl over 4 days')).toBeInTheDocument()

    await userEvent.type(cell('Sand Creek 11 Water reading'), '500')
    expect(within(meterRow(/Sand Creek 11/)).getByText('0.00 bbl')).toBeInTheDocument()
    expect(screen.getByText('5 of 7 read')).toBeInTheDocument()
    expect(screen.getByRole('status')).toHaveTextContent('4 readings not saved')
  })

  it('flags a negative volume with the hint about a new meter, until the adjustment is given', async () => {
    answer()
    renderWithProviders(<InjectionSheetPage />, { ...gaugingGranted, ...at() })
    await screen.findByRole('region', { name: 'Injection readings' })

    await userEvent.type(cell('Coyote Wash 3 Water reading'), '210')
    const target = meterRow(/Coyote Wash 3/)
    expect(within(target).getByText('-88,740.00 bbl')).toHaveClass('text-red-700')
    expect(within(target).getByRole('alert')).toHaveTextContent("New meter? Put the old meter's last reading in Adjustment.")
    // It is a warning, not a refusal: the reading can be saved as it is.
    expect(screen.getByRole('button', { name: 'Save' })).toBeEnabled()

    await userEvent.type(cell('Coyote Wash 3 Water adjustment'), '88950')
    expect(within(target).getByText('210.00 bbl')).not.toHaveClass('text-red-700')
    expect(within(target).queryByRole('alert')).not.toBeInTheDocument()
  })

  it('saves only the rows that changed, removes an emptied reading, and shows what the server sends back', async () => {
    const after = sheet({ version: 'v2', rows: [row('Mesa Verde Unit 14', { lastReading: 412880 }), row('Mesa Verde Unit 19', { reading: 96702, adjustment: 0, tubingPressure: 1240, volume: 292 }), ...sheet().rows.slice(2)] })
    const state = answer(sheet(), after)
    renderWithProviders(<InjectionSheetPage />, { ...gaugingGranted, ...at() })
    await screen.findByRole('region', { name: 'Injection readings' })

    await userEvent.type(cell('Mesa Verde Unit 19 Water reading'), '96702')
    await userEvent.type(cell('Mesa Verde Unit 19 Water tubing psi'), '1240')
    await userEvent.clear(cell('Mesa Verde Unit 14 Water reading'))
    expect(screen.getByText('This reading will be removed.')).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(screen.getByRole('status')).toHaveTextContent('Saved.'))
    expect(state.saves).toEqual([
      {
        date: '2026-12-08',
        version: 'v1',
        rows: [
          { completionId: 'comp-mesa-verde-unit-14', product: 1, remove: true },
          { completionId: 'comp-mesa-verde-unit-19', product: 1, reading: 96702, adjustment: 0, tubingPressure: 1240, casingPressure: null, comments: null },
        ],
      },
    ])
    expect(cell('Mesa Verde Unit 14 Water reading')).toHaveValue('')
    expect(cell('Mesa Verde Unit 19 Water reading')).not.toHaveAttribute('data-changed')
    expect(state.reads).toHaveLength(1)
  })

  it('says beside the cell what stands in the way of a save, and can discard', async () => {
    answer()
    renderWithProviders(<InjectionSheetPage />, { ...gaugingGranted, ...at() })
    await screen.findByRole('region', { name: 'Injection readings' })

    await userEvent.type(cell('Mesa Verde Unit 19 Water tubing psi'), '1240')
    const reading = cell('Mesa Verde Unit 19 Water reading')
    expect(within(reading.parentElement!).getByRole('alert')).toHaveTextContent('Give the reading, or clear the rest of the row.')
    expect(screen.getByRole('status')).toHaveTextContent('1 reading not saved · 1 cell to fix')
    expect(screen.getByRole('button', { name: 'Save' })).toBeDisabled()
    await userEvent.click(screen.getByRole('button', { name: 'Discard changes' }))
    expect(cell('Mesa Verde Unit 19 Water tubing psi')).toHaveValue('')
    expect(screen.getByRole('status')).toHaveTextContent('Nothing to save.')
  })

  it('takes its day from the address, moves a day at a time and never past today', async () => {
    const state = answer()
    const { router } = renderWithProviders(<InjectionSheetPage />, { ...gaugingGranted, ...at('?date=2026-12-06') })
    await screen.findByRole('region', { name: 'Injection readings' })
    expect(state.reads).toEqual(['2026-12-06'])
    expect(screen.getByText('Injection readings for one day: Sunday, December 6, 2026.')).toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: 'Next day' }))
    await waitFor(() => expect(router.state.location.search).toEqual({ date: '2026-12-07' }))
    await userEvent.click(screen.getByRole('button', { name: 'Next day' }))
    // Today is the address without a date.
    await waitFor(() => expect(router.state.location.search).toEqual({}))
    await waitFor(() => expect(screen.getByRole('button', { name: 'Next day' })).toBeDisabled())
    expect(screen.queryByRole('button', { name: 'Today' })).not.toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Previous day' }))
    await waitFor(() => expect(router.state.location.search).toEqual({ date: '2026-12-07' }))
    await userEvent.click(await screen.findByRole('button', { name: 'Today' }))
    await waitFor(() => expect(router.state.location.search).toEqual({}))
  })

  it('opens today when the address asks for a day after it', async () => {
    const state = answer()
    renderWithProviders(<InjectionSheetPage />, { ...gaugingGranted, ...at('?date=2026-12-25') })
    await screen.findByRole('region', { name: 'Injection readings' })
    expect(state.reads).toEqual(['2026-12-08'])
  })

  it('leaves rows on a closed day read-only and says through when', async () => {
    answer(
      sheet({
        rows: [
          row('Mesa Verde Unit 14', { canChange: false, closedThrough: '2026-12-08', reading: 413205, volume: 325 }),
          row('Mesa Verde Unit 19'),
        ],
      }),
    )
    renderWithProviders(<InjectionSheetPage />, { ...gaugingGranted, ...at() })
    await screen.findByRole('region', { name: 'Injection readings' })

    expect(within(meterRow(/Mesa Verde Unit 14/)).getByText('Closed through Dec 8')).toBeInTheDocument()
    expect(cell('Mesa Verde Unit 14 Water reading')).toHaveAttribute('readonly')
    expect(cell('Mesa Verde Unit 19 Water reading')).not.toHaveAttribute('readonly')
    expect(screen.getByRole('button', { name: 'Save' })).toBeInTheDocument()
  })

  it('is read-only without the permission to enter', async () => {
    answer(sheet({ canEnter: false, rows: sheet().rows.map((x) => ({ ...x, canChange: false })) }))
    renderWithProviders(<InjectionSheetPage />, { ...viewOnly, ...at() })

    expect(await screen.findByText('You can read this sheet but not change it.')).toBeInTheDocument()
    expect(cell('Mesa Verde Unit 19 Water reading')).toHaveAttribute('readonly')
    expect(screen.queryByRole('button', { name: 'Save' })).not.toBeInTheDocument()
  })

  it('asks before leaving for another day or another page with unsaved changes', async () => {
    const state = answer()
    const { router } = renderWithProviders(<InjectionSheetPage />, { ...gaugingGranted, ...at() })
    await screen.findByRole('region', { name: 'Injection readings' })

    await userEvent.type(cell('Mesa Verde Unit 19 Water reading'), '96702')
    await userEvent.click(screen.getByRole('button', { name: 'Previous day' }))
    let dialog = await screen.findByRole('dialog', { name: 'Leave without saving?' })
    expect(within(dialog).getByText('The injection sheet for Dec 8 has 1 change that is not saved.')).toBeInTheDocument()
    await userEvent.click(within(dialog).getByRole('button', { name: 'Stay' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(router.state.location.search).toEqual({})
    expect(cell('Mesa Verde Unit 19 Water reading')).toHaveValue('96702')

    await userEvent.click(screen.getByRole('link', { name: 'Batteries' }))
    dialog = await screen.findByRole('dialog', { name: 'Leave without saving?' })
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save and go' }))
    await waitFor(() => expect(router.state.location.pathname).toBe('/gauging'))
    expect(state.saves).toHaveLength(1)
  })

  it('says the sheet changed underneath and offers to reload, keeping what was typed', async () => {
    const state = answer(sheet(), sheet(), () => refusal('WellStrap:Gauging:SheetChanged', 'Someone else saved this sheet.'))
    renderWithProviders(<InjectionSheetPage />, { ...gaugingGranted, ...at() })
    await screen.findByRole('region', { name: 'Injection readings' })

    await userEvent.type(cell('Mesa Verde Unit 19 Water reading'), '96702')
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))
    const dialog = await screen.findByRole('dialog', { name: 'This sheet was changed by someone else' })
    expect(dialog).toHaveTextContent('Someone saved the injection sheet for Dec 8 while you were typing.')

    state.data = sheet({ version: 'v2', rows: sheet().rows.map((x) => (x.name === 'Cinder Draw 5' ? { ...x, reading: 1205530, volume: 300, isEstimated: true } : x)) })
    await userEvent.click(within(dialog).getByRole('button', { name: 'Reload the sheet' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(cell('Cinder Draw 5 Water reading')).toHaveValue('1205530')
    expect(within(meterRow(/Cinder Draw 5/)).getByText('est.')).toBeInTheDocument()
    expect(cell('Mesa Verde Unit 19 Water reading')).toHaveValue('96702')
  })

  it('says when no well injects that day', async () => {
    answer(sheet({ rows: [] }))
    renderWithProviders(<InjectionSheetPage />, { ...gaugingGranted, ...at() })
    expect(await screen.findByText('No active injection well on this day.')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Save' })).not.toBeInTheDocument()
  })
})
