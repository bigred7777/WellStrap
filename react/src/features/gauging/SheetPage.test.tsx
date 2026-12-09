import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { refusal } from '@/features/setup/testData'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import type { SaveSheetInput, Sheet } from './api'
import { SheetPage } from './SheetPage'
import { gaugingGranted, production, sheet, sheetMeter, sheetTank, sheetTicket, viewOnly } from './testData'

const at = (date = '2026-12-08') => ({ route: `/gauging/bat-1/${date}` })

/** Answers the sheet's read with whatever the test has put in `current`, for the day asked, and counts the reads. */
function answer(initial: Sheet = sheet()) {
  const state = { current: initial, reads: [] as string[], saves: [] as SaveSheetInput[] }
  server.use(
    http.get('*/api/app/gauging/bat-1/sheet', ({ request }) => {
      state.reads.push(new URL(request.url).search)
      // The server answers for the day it was asked about.
      return HttpResponse.json({ ...state.current, date: new URL(request.url).searchParams.get('Date') })
    }),
  )
  return state
}

/** The mockup's day once it has been saved. */
const savedDay = (overrides: Partial<Sheet> = {}): Sheet =>
  sheet({
    version: 'v2',
    tanks: [
      sheetTank('1', { previousHeight: 122, previousVolume: 203.74, height: 171, waterInOil: 0, volume: 285.57 }),
      sheetTank('2', { previousHeight: 96.25, previousVolume: 160.74, height: 45, waterInOil: 0, volume: 75.15, comments: 'Hauled this morning' }),
      sheetTank('Water', { product: 2, nominalCapacity: 300, previousHeight: 60, previousVolume: 100.2, height: 84.5, waterInOil: 0, volume: 141.12 }),
    ],
    meters: [sheetMeter('Gas sales', { reading: 184409, adjustment: 0, volume: 189 })],
    tickets: [sheetTicket()],
    production: production({
      oil: 81.83, oilStock: 360.72, oilPreviousStock: 364.48, oilTickets: 85.59,
      water: 40.92, waterStock: 141.12, waterPreviousStock: 100.2, gas: 189, gasMeters: 189,
    }),
    ...overrides,
  })

const cell = (name: string) => screen.getByRole('textbox', { name })
const day = (product: string) => within(screen.getByRole('region', { name: `${product} for the day` }))
const partsOf = (product: string) =>
  day(product).getAllByRole('term').map((term) => `${term.textContent}=${term.nextElementSibling?.textContent}`)

describe('SheetPage', () => {
  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['Date'] })
    vi.setSystemTime(new Date(2026, 11, 8, 9, 0, 0))
  })

  afterEach(() => {
    vi.useRealTimers()
  })

  it('shows each tank with yesterday beside today, and each meter with its last reading', async () => {
    const state = answer()
    renderWithProviders(<SheetPage />, { ...gaugingGranted, ...at() })

    expect(await screen.findByRole('heading', { name: 'Mesa Verde Central' })).toBeInTheDocument()
    expect(state.reads).toEqual(['?Date=2026-12-08'])
    expect(screen.getByText('Tuesday, December 8, 2026 · North route · 3 tanks · 1 meter')).toBeInTheDocument()

    const tank1 = within(screen.getByRole('row', { name: 'Tank 1' })).getAllByRole('cell')
    expect(tank1.slice(0, 3).map((x) => x.textContent)).toEqual(['1 Oil · 500 bbl', `10' 2"`, '203.74'])
    expect(cell('Tank 1 height')).toHaveValue('')
    const tank2 = within(screen.getByRole('row', { name: 'Tank 2' })).getAllByRole('cell')
    expect(tank2.slice(1, 3).map((x) => x.textContent)).toEqual([`8' 0 1/4"`, '160.74'])

    // A water tank has no water-in-oil cell.
    expect(screen.queryByRole('textbox', { name: 'Tank Water water in oil' })).not.toBeInTheDocument()
    expect(cell('Tank 1 water in oil')).toBeInTheDocument()

    const meter = within(screen.getByRole('row', { name: 'Gas sales' })).getAllByRole('cell')
    expect(meter.slice(0, 2).map((x) => x.textContent)).toEqual(['Gas sales Gas · counted', '184,220 on Dec 7'])
    expect(screen.getByText('No loads hauled this day.')).toBeInTheDocument()
    expect(screen.getByText(/The day before: oil 76.40 · water 38.10 · gas 181/)).toBeInTheDocument()
    expect(screen.getByText(/nothing entered yet/)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Save' })).toBeDisabled()
    expect(screen.getByRole('link', { name: '← Gauging' })).toHaveAttribute('href', '/gauging')
  })

  it('says when the last gauge was not yesterday', async () => {
    answer(sheet({ tanks: [sheetTank('1', { previousDate: '2026-12-05', previousHeight: 100, previousVolume: 167 }), sheetTank('2', { previousDate: null })] }))
    renderWithProviders(<SheetPage />, { ...gaugingGranted, ...at() })

    const tank1 = within(await screen.findByRole('row', { name: 'Tank 1' }))
    expect(tank1.getAllByRole('cell')[1]).toHaveTextContent(`8' 4" on Dec 5`)
    expect(tank1.getByRole('button', { name: 'Tank 1: same as last gauge' })).toHaveTextContent('Same as last gauge')
    const tank2 = within(screen.getByRole('row', { name: 'Tank 2' }))
    expect(tank2.getAllByRole('cell')[1]).toHaveTextContent('none')
    expect(tank2.queryByRole('button')).not.toBeInTheDocument()
  })

  it('reads heights typed as feet and inches or as inches and shows them back', async () => {
    answer()
    renderWithProviders(<SheetPage />, { ...gaugingGranted, ...at() })
    await screen.findByRole('heading', { name: 'Mesa Verde Central' })

    await userEvent.type(cell('Tank 1 height'), '14 3')
    const row = within(screen.getByRole('row', { name: 'Tank 1' }))
    expect(row.getByText(`14' 3"`)).toBeInTheDocument()
    expect(row.getAllByRole('cell')[4]).toHaveTextContent('285.57')
    expect(cell('Tank 1 height')).toHaveAttribute('data-changed', 'true')

    await userEvent.type(cell('Tank Water height'), '84.5')
    const water = within(screen.getByRole('row', { name: 'Tank Water' }))
    expect(water.getByText(`7' 0 1/2"`)).toBeInTheDocument()
    expect(water.getAllByRole('cell')[4]).toHaveTextContent('141.12')

    // Something that is not a height says so under the cell, and nothing can be saved until it is put right.
    await userEvent.type(cell('Tank 2 height'), '12 13')
    const bad = within(screen.getByRole('row', { name: 'Tank 2' }))
    expect(bad.getByRole('alert')).toHaveTextContent('Not a height. Try 12 6, 12-6.5 or 150.')
    expect(cell('Tank 2 height')).toHaveAttribute('aria-invalid', 'true')
    expect(screen.getByText('3 changes not saved · 1 cell to fix')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Save' })).toBeDisabled()

    await userEvent.clear(cell('Tank 2 height'))
    await userEvent.type(cell('Tank 2 height'), `3'9"`)
    expect(within(screen.getByRole('row', { name: 'Tank 2' })).getByText(`3' 9"`)).toBeInTheDocument()
    expect(screen.getByText('3 changes not saved')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Save' })).toBeEnabled()
  })

  it('updates the day as values are typed, with the parts laid out', async () => {
    answer()
    renderWithProviders(<SheetPage />, { ...gaugingGranted, ...at() })
    await screen.findByRole('heading', { name: 'Mesa Verde Central' })
    expect(screen.queryByRole('region', { name: 'Oil for the day' })).not.toBeInTheDocument()

    await userEvent.type(cell('Tank 1 height'), '14 3')
    expect(screen.getByText(/as typed, not saved yet/)).toBeInTheDocument()
    expect(partsOf('Oil')).toEqual(['Stock today=285.57', '− Stock the day before=203.74', '+ Run tickets=0.00', '+ Meters=0.00', '+ Direct entry=0.00', 'Oil=81.83'])

    // Tank 2 was hauled: its stock falls, and the ticket puts the load back.
    await userEvent.type(cell('Tank 2 height'), '3 9')
    expect(day('Oil').getByText('-3.76', { selector: 'p' })).toBeInTheDocument()
    expect(day('Oil').getByText('Negative: check the gauges and tickets.')).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Add a run ticket' }))
    await userEvent.selectOptions(screen.getByRole('combobox', { name: 'Ticket 1 tank' }), '2')
    await userEvent.type(cell('Ticket 1 number'), 'RT-20418')
    await userEvent.type(cell('Ticket 1 opening'), '8 0.25')
    await userEvent.type(cell('Ticket 1 closing'), '3 9')
    expect(screen.getByLabelText('Ticket 1 counts as')).toHaveTextContent('85.59 bbl')
    expect(partsOf('Oil')).toEqual(['Stock today=360.72', '− Stock the day before=364.48', '+ Run tickets=85.59', '+ Meters=0.00', '+ Direct entry=0.00', 'Oil=81.83'])
    expect(day('Oil').queryByText(/Negative/)).not.toBeInTheDocument()

    await userEvent.type(cell('Tank Water height'), '84.5')
    await userEvent.type(cell('Gas sales reading'), '184409')
    expect(within(screen.getByRole('row', { name: 'Gas sales' })).getAllByRole('cell')[4]).toHaveTextContent('189 MCF')
    expect(partsOf('Water')).toEqual(['Stock today=141.12', '− Stock the day before=100.20', '+ Run tickets=0.00', '+ Meters=0.00', '+ Direct entry=0.00', 'Water=40.92'])
    expect(partsOf('Gas')).toEqual(['Meters=189.00', '+ Direct entry=0.00', 'Gas=189.00'])

    await userEvent.type(cell('Direct oil'), '-1.83')
    expect(partsOf('Oil').slice(-2)).toEqual(['+ Direct entry=-1.83', 'Oil=80.00'])
  })

  it('fills a tank row with "Same as yesterday"', async () => {
    answer(sheet({ tanks: [sheetTank('1', { previousHeight: 96.25, previousVolume: 160.74, previousWaterInOil: 2.5 })] }))
    renderWithProviders(<SheetPage />, { ...gaugingGranted, ...at() })

    await userEvent.click(await screen.findByRole('button', { name: 'Tank 1: same as last gauge' }))
    expect(screen.getByRole('button', { name: 'Tank 1: same as last gauge' })).toHaveTextContent('Same as yesterday')
    expect(cell('Tank 1 height')).toHaveValue('8 0.25')
    expect(cell('Tank 1 water in oil')).toHaveValue('2.5')
    expect(within(screen.getByRole('row', { name: 'Tank 1' })).getByText(`8' 0 1/4"`, { selector: 'p' })).toBeInTheDocument()
    expect(day('Oil').getByText('0.00', { selector: 'p' })).toBeInTheDocument()
  })

  it('moves through every cell in reading order with Tab, and to the next cell with Enter', async () => {
    answer(sheet({ tanks: [sheetTank('1', { previousHeight: 122, previousVolume: 203.74 }), sheetTank('Water', { product: 2 })] }))
    renderWithProviders(<SheetPage />, { ...gaugingGranted, ...at() })
    await screen.findByRole('heading', { name: 'Mesa Verde Central' })

    cell('Tank 1 height').focus()
    const order: string[] = []
    for (let i = 0; i < 16; i++) {
      await userEvent.tab()
      order.push(document.activeElement?.getAttribute('aria-label') ?? document.activeElement?.textContent ?? '')
    }

    expect(order).toEqual([
      'Tank 1 water in oil', 'Tank 1 seal off', 'Tank 1 seal on', 'Tank 1 comment', 'Tank 1: same as last gauge',
      'Tank Water height', 'Tank Water seal off', 'Tank Water seal on', 'Tank Water comment',
      'Gas sales reading', 'Gas sales adjustment', 'Gas sales comment',
      'Add a run ticket',
      'Direct oil', 'Direct water', 'Direct gas',
    ])

    // Enter skips the buttons: it goes from cell to cell.
    cell('Tank 1 comment').focus()
    await userEvent.keyboard('{Enter}')
    expect(document.activeElement).toBe(cell('Tank Water height'))
    await userEvent.keyboard('5 0{Enter}')
    expect(document.activeElement).toBe(cell('Tank Water seal off'))
    expect(cell('Tank Water height')).toHaveValue('5 0')
  })

  it("saves only what changed and shows the server's figures afterwards", async () => {
    const state = answer(savedDay())
    server.use(
      http.post('*/api/app/gauging/bat-1/save-sheet', async ({ request }) => {
        state.saves.push((await request.json()) as SaveSheetInput)
        state.current = savedDay({
          version: 'v3',
          tanks: [
            sheetTank('1', { previousHeight: 122, previousVolume: 203.74, height: 172, waterInOil: 1.5, volume: 287.24 }),
            ...savedDay().tanks.slice(1),
          ],
          production: production({ oil: 82, oilStock: 360.89, oilPreviousStock: 364.48, oilTickets: 85.59, water: 42.42, gas: 189, gasMeters: 189 }),
        })
        return HttpResponse.json(state.current)
      }),
    )
    renderWithProviders(<SheetPage />, { ...gaugingGranted, ...at() })
    await screen.findByRole('heading', { name: 'Mesa Verde Central' })

    // What is saved shows in the cells, and the day is the server's.
    expect(cell('Tank 1 height')).toHaveValue('14 3')
    expect(cell('Tank 2 comment')).toHaveValue('Hauled this morning')
    expect(cell('Ticket 1 number')).toHaveValue('RT-20418')
    expect(screen.getByText(/as saved/)).toBeInTheDocument()
    expect(day('Oil').getByText('81.83', { selector: 'p' })).toBeInTheDocument()
    expect(screen.getByText('Nothing to save.')).toBeInTheDocument()

    await userEvent.clear(cell('Tank 1 height'))
    await userEvent.type(cell('Tank 1 height'), '14 4')
    expect(within(screen.getByRole('row', { name: 'Tank 1' })).getByText(`14' 4" · was 14' 3"`)).toBeInTheDocument()
    await userEvent.type(cell('Tank 1 water in oil'), '1.5')
    expect(screen.getByText('1 change not saved')).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByText('Saved.')).toBeInTheDocument()
    expect(state.saves).toEqual([
      {
        date: '2026-12-08', version: 'v2', readings: [], tickets: [],
        gauges: [{ tankId: 'tank-1', height: 172, waterInOil: 1.5, sealOff: null, sealOn: null, comments: null }],
      },
    ])
    expect(cell('Tank 1 height')).toHaveValue('14 4')
    expect(cell('Tank 1 height')).not.toHaveAttribute('data-changed')
    expect(screen.getByText(/as saved/)).toBeInTheDocument()
    expect(day('Oil').getByText('82.00', { selector: 'p' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Save' })).toBeDisabled()

    // Typing a cell back to what is saved is no change at all.
    await userEvent.type(cell('Tank 2 comment'), '!')
    expect(screen.getByText('1 change not saved')).toBeInTheDocument()
    await userEvent.type(cell('Tank 2 comment'), '{Backspace}')
    expect(screen.queryByText(/not saved/)).not.toBeInTheDocument()
  })

  it('removes an entry when its cell is emptied, and can discard what was typed', async () => {
    const state = answer(savedDay())
    server.use(
      http.post('*/api/app/gauging/bat-1/save-sheet', async ({ request }) => {
        state.saves.push((await request.json()) as SaveSheetInput)
        return HttpResponse.json(savedDay({ version: 'v3' }))
      }),
    )
    renderWithProviders(<SheetPage />, { ...gaugingGranted, ...at() })
    await screen.findByRole('heading', { name: 'Mesa Verde Central' })

    await userEvent.clear(cell('Tank Water height'))
    expect(within(screen.getByRole('row', { name: 'Tank Water' })).getByText(`was 7' 0 1/2" · this entry will be removed`)).toBeInTheDocument()
    await userEvent.clear(cell('Gas sales reading'))
    expect(within(screen.getByRole('row', { name: 'Gas sales' })).getByText('was 184,409 · this entry will be removed')).toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: 'Discard changes' }))
    expect(cell('Tank Water height')).toHaveValue('7 0.5')
    expect(cell('Gas sales reading')).toHaveValue('184409')
    expect(screen.getByText('Nothing to save.')).toBeInTheDocument()

    await userEvent.clear(cell('Tank Water height'))
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(state.saves).toHaveLength(1))
    expect(state.saves[0].gauges).toEqual([{ tankId: 'tank-water', remove: true }])
  })

  it('shows a refusal and keeps what was typed', async () => {
    answer()
    server.use(
      http.post('*/api/app/gauging/bat-1/save-sheet', () =>
        refusal('WellStrap:Gauging:InactiveEquipment', 'That tank or meter is inactive and cannot take a new entry.'),
      ),
    )
    renderWithProviders(<SheetPage />, { ...gaugingGranted, ...at() })
    await screen.findByRole('heading', { name: 'Mesa Verde Central' })

    await userEvent.type(cell('Tank 1 height'), '14 3')
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('That tank or meter is inactive and cannot take a new entry.')
    expect(cell('Tank 1 height')).toHaveValue('14 3')
    expect(screen.getByText('1 change not saved')).toBeInTheDocument()

    // What the sheet can tell is wrong it says beside the cell, before anything is sent.
    await userEvent.type(cell('Tank 1 water in oil'), '999')
    expect(within(screen.getByRole('row', { name: 'Tank 1' })).getByRole('alert')).toHaveTextContent('More than the tank holds at that height.')
    expect(screen.getByRole('button', { name: 'Save' })).toBeDisabled()
  })

  it('says the sheet changed underneath and offers to reload', async () => {
    const state = answer()
    server.use(
      http.post('*/api/app/gauging/bat-1/save-sheet', () => refusal('WellStrap:Gauging:SheetChanged', 'Someone else saved this battery and day.')),
    )
    renderWithProviders(<SheetPage />, { ...gaugingGranted, ...at() })
    await screen.findByRole('heading', { name: 'Mesa Verde Central' })

    await userEvent.type(cell('Tank 1 height'), '14 3')
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))
    const dialog = await screen.findByRole('dialog', { name: 'This sheet was changed by someone else' })
    expect(within(dialog).getByText(/Nothing of yours was saved/)).toBeInTheDocument()

    // The other person gauged tank 2 and read the meter. Reloading shows theirs and keeps what was typed here.
    state.current = sheet({
      version: 'v9',
      tanks: [sheet().tanks[0], sheetTank('2', { previousHeight: 96.25, previousVolume: 160.74, height: 100, waterInOil: 0, volume: 167 }), sheet().tanks[2]],
      meters: [sheetMeter('Gas sales', { reading: 184400, adjustment: 0, volume: 180 })],
    })
    await userEvent.click(within(dialog).getByRole('button', { name: 'Reload the sheet' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(state.reads).toHaveLength(2)
    expect(cell('Tank 2 height')).toHaveValue('8 4')
    expect(cell('Gas sales reading')).toHaveValue('184400')
    expect(cell('Tank 1 height')).toHaveValue('14 3')
    expect(cell('Tank 1 height')).toHaveAttribute('data-changed', 'true')
    expect(cell('Tank 2 height')).not.toHaveAttribute('data-changed')
    expect(screen.getByText('1 change not saved')).toBeInTheDocument()
  })

  it('adds, edits and removes run tickets, by heights or by barrels', async () => {
    const state = answer(savedDay())
    server.use(
      http.post('*/api/app/gauging/bat-1/save-sheet', async ({ request }) => {
        state.saves.push((await request.json()) as SaveSheetInput)
        return HttpResponse.json(savedDay({ version: 'v3' }))
      }),
    )
    renderWithProviders(<SheetPage />, { ...gaugingGranted, ...at() })
    await screen.findByRole('heading', { name: 'Mesa Verde Central' })

    // The saved ticket, entered by gauges: the barrels cell is closed to typing.
    expect(cell('Ticket 1 opening')).toHaveValue('8 0.25')
    expect(cell('Ticket 1 barrels')).toBeDisabled()
    expect(screen.getByLabelText('Ticket 1 counts as')).toHaveTextContent('85.59 bbl')
    expect(screen.getByRole('combobox', { name: 'Ticket 1 disposition' })).toHaveValue('disp-sale')
    await userEvent.clear(cell('Ticket 1 BS&W'))
    await userEvent.type(cell('Ticket 1 BS&W'), '0.5')

    // A new one by barrels, on the water tank.
    await userEvent.click(screen.getByRole('button', { name: 'Add a run ticket' }))
    expect(screen.getAllByRole('listitem').map((x) => x.getAttribute('aria-label'))).toEqual(['Ticket 1', 'Ticket 2'])
    await userEvent.selectOptions(screen.getByRole('combobox', { name: 'Ticket 2 tank' }), 'Water')
    await userEvent.selectOptions(screen.getByRole('combobox', { name: 'Ticket 2 disposition' }), 'Disposal')
    await userEvent.selectOptions(screen.getByRole('combobox', { name: 'Ticket 2 hauled by' }), 'Plains Transport')
    expect(within(screen.getByRole('listitem', { name: 'Ticket 2' })).getAllByRole('alert').map((x) => x.textContent)).toEqual([
      'Give the ticket number.',
      'Give opening and closing gauges, or barrels, but not both.',
    ])
    await userEvent.type(cell('Ticket 2 number'), 'W-7')
    await userEvent.type(cell('Ticket 2 barrels'), '90')
    expect(cell('Ticket 2 opening')).toBeDisabled()
    expect(screen.getByLabelText('Ticket 2 counts as')).toHaveTextContent('90.00 bbl')
    expect(partsOf('Water')[2]).toBe('+ Run tickets=90.00')

    // A third, added by mistake and taken away again, is never sent.
    await userEvent.click(screen.getByRole('button', { name: 'Add a run ticket' }))
    await userEvent.click(screen.getByRole('button', { name: 'Remove ticket 3' }))
    expect(screen.getAllByRole('listitem')).toHaveLength(2)

    await userEvent.click(screen.getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(state.saves).toHaveLength(1))
    expect(state.saves[0].tickets).toEqual([
      {
        id: 'ticket-1', tankId: 'tank-2', ticketNumber: 'RT-20418', openingHeight: 96.25, closingHeight: 45, barrels: null,
        dispositionId: 'disp-sale', purchaserTransporterId: 'hauler-1', bsAndW: 0.5, gravity: 38.4, temperature: 62,
        sealOff: null, sealOn: null, time: null, comments: null,
      },
      {
        tankId: 'tank-water', ticketNumber: 'W-7', openingHeight: null, closingHeight: null, barrels: 90, dispositionId: 'disp-disposal',
        purchaserTransporterId: 'hauler-1', bsAndW: null, gravity: null, temperature: null, sealOff: null, sealOn: null, time: null, comments: null,
      },
    ])

    // Removing a saved ticket takes its load out of the day, and can be thought better of.
    await screen.findByText('Saved.')
    await userEvent.click(screen.getByRole('button', { name: 'Remove ticket 1' }))
    expect(screen.queryByRole('listitem')).not.toBeInTheDocument()
    expect(partsOf('Oil')[2]).toBe('+ Run tickets=0.00')
    expect(screen.getByText(/1 saved ticket will be removed when the sheet is saved\./)).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Keep it' }))
    expect(screen.getByRole('listitem', { name: 'Ticket 1' })).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Remove ticket 1' }))
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(state.saves).toHaveLength(2))
    expect(state.saves[1].tickets).toEqual([{ id: 'ticket-1', remove: true, tankId: 'tank-2' }])
  })

  it('marks estimates "est." and flags a negative figure', async () => {
    // A day nobody gauged, between two gauges: the stored volumes are estimates.
    answer(
      sheet({
        date: '2026-12-06',
        tanks: [sheetTank('1', { previousDate: '2026-12-05', previousHeight: 120, previousVolume: 200.4, volume: 210.42, isEstimated: true })],
        meters: [sheetMeter('Gas sales', { previousDate: '2026-12-05', volume: 100.33, isEstimated: true })],
        production: production({
          date: '2026-12-06', oil: -10.02, oilStock: 190.38, oilPreviousStock: 200.4, isOilEstimated: true, gas: 100.33, gasMeters: 100.33, isGasEstimated: true,
        }),
        previousProduction: null,
      }),
    )
    renderWithProviders(<SheetPage />, { ...gaugingGranted, ...at('2026-12-06') })
    await screen.findByRole('heading', { name: 'Mesa Verde Central' })

    expect(within(screen.getByRole('row', { name: 'Tank 1' })).getAllByRole('cell')[4]).toHaveTextContent('210.42est.')
    expect(within(screen.getByRole('row', { name: 'Gas sales' })).getAllByRole('cell')[4]).toHaveTextContent('100.33 MCFest.')
    expect(day('Oil').getByText('est.')).toBeInTheDocument()
    expect(day('Oil').getByText('-10.02', { selector: 'p' })).toHaveClass('text-red-700')
    expect(day('Oil').getByText('Negative: check the gauges and tickets.')).toBeInTheDocument()
    expect(day('Gas').getByText('est.')).toBeInTheDocument()
    expect(day('Water').queryByText('est.')).not.toBeInTheDocument()
    expect(day('Water').queryByText(/Negative/)).not.toBeInTheDocument()
  })

  it('is read-only on a closed day and says through when', async () => {
    answer(savedDay({ date: '2026-11-30', isClosed: true, closedThrough: '2026-11-30', canChange: false }))
    renderWithProviders(<SheetPage />, { ...gaugingGranted, ...at('2026-11-30') })
    await screen.findByRole('heading', { name: 'Mesa Verde Central' })

    expect(screen.getByText(/is closed through Nov 30, 2026\./)).toHaveTextContent('This day can be read but not changed.')
    for (const name of ['Tank 1 height', 'Tank 2 comment', 'Gas sales reading', 'Ticket 1 number', 'Direct oil']) {
      expect(cell(name)).toHaveAttribute('readonly')
    }

    expect(screen.getByRole('combobox', { name: 'Ticket 1 tank' })).toBeDisabled()
    for (const name of ['Save', 'Add a run ticket', 'Remove ticket 1', 'Tank 1: same as last gauge', 'Discard changes']) {
      expect(screen.queryByRole('button', { name })).not.toBeInTheDocument()
    }

    await userEvent.type(cell('Tank 1 height'), '9')
    expect(cell('Tank 1 height')).toHaveValue('14 3')
    expect(day('Oil').getByText('81.83', { selector: 'p' })).toBeInTheDocument()
  })

  it('lets someone with the close permission change a closed day, and says so', async () => {
    answer(savedDay({ date: '2026-11-30', isClosed: true, closedThrough: '2026-11-30', canChange: true }))
    renderWithProviders(<SheetPage />, { ...gaugingGranted, ...at('2026-11-30') })
    await screen.findByRole('heading', { name: 'Mesa Verde Central' })

    expect(screen.getByText(/is closed through Nov 30, 2026\./)).toHaveTextContent('You may still change this day.')
    expect(cell('Tank 1 height')).not.toHaveAttribute('readonly')
    expect(screen.getByRole('button', { name: 'Save' })).toBeInTheDocument()
  })

  it('asks before leaving with unsaved changes', async () => {
    const state = answer()
    server.use(
      http.post('*/api/app/gauging/bat-1/save-sheet', async ({ request }) => {
        state.saves.push((await request.json()) as SaveSheetInput)
        return HttpResponse.json(savedDay())
      }),
    )
    const { router } = renderWithProviders(<SheetPage />, { ...gaugingGranted, ...at() })
    await screen.findByRole('heading', { name: 'Mesa Verde Central' })

    await userEvent.type(cell('Tank 1 height'), '14 3')
    await userEvent.click(screen.getByRole('link', { name: '← Gauging' }))
    let dialog = await screen.findByRole('dialog', { name: 'Leave without saving?' })
    expect(within(dialog).getByText('Mesa Verde Central for Dec 8 has 1 change that is not saved.')).toBeInTheDocument()
    expect(router.state.location.pathname).toBe('/gauging/bat-1/2026-12-08')

    // Stay: still here, still typed.
    await userEvent.click(within(dialog).getByRole('button', { name: 'Stay' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(router.state.location.pathname).toBe('/gauging/bat-1/2026-12-08')
    expect(cell('Tank 1 height')).toHaveValue('14 3')

    // Save and go: saved first, then away.
    await userEvent.click(screen.getByRole('link', { name: '← Gauging' }))
    dialog = await screen.findByRole('dialog', { name: 'Leave without saving?' })
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save and go' }))
    await waitFor(() => expect(router.state.location.pathname).toBe('/gauging'))
    expect(state.saves).toHaveLength(1)
  })

  it('leaves and discards when asked to, and does not ask when nothing was typed', async () => {
    answer()
    const { router } = renderWithProviders(<SheetPage />, { ...gaugingGranted, ...at() })
    await screen.findByRole('heading', { name: 'Mesa Verde Central' })

    await userEvent.type(cell('Tank 1 height'), '14 3')
    await userEvent.click(screen.getByRole('button', { name: 'Previous day, Dec 7' }))
    const dialog = await screen.findByRole('dialog', { name: 'Leave without saving?' })
    await userEvent.click(within(dialog).getByRole('button', { name: 'Leave and discard' }))
    await waitFor(() => expect(router.state.location.pathname).toBe('/gauging/bat-1/2026-12-07'))

    // The new day starts with nothing typed, so going on asks nothing.
    await screen.findByRole('heading', { name: 'Mesa Verde Central' })
    expect(cell('Tank 1 height')).toHaveValue('')
    await userEvent.click(screen.getByRole('link', { name: '← Gauging' }))
    await waitFor(() => expect(router.state.location.pathname).toBe('/gauging'))
    expect(router.state.location.search).toEqual({ date: '2026-12-07' })
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  })

  it('moves to the previous and next day for the same battery, never past today', async () => {
    const state = answer()
    const { router } = renderWithProviders(<SheetPage />, { ...gaugingGranted, ...at('2026-12-07') })
    await screen.findByRole('heading', { name: 'Mesa Verde Central' })
    expect(state.reads).toEqual(['?Date=2026-12-07'])
    // The same battery and day's well tests are one step away.
    expect(screen.getByRole('link', { name: 'Well tests' })).toHaveAttribute('href', '/gauging/tests/bat-1/2026-12-07')

    await userEvent.click(screen.getByRole('button', { name: 'Next day' }))
    await waitFor(() => expect(router.state.location.pathname).toBe('/gauging/bat-1/2026-12-08'))
    await waitFor(() => expect(screen.getByRole('button', { name: 'Next day' })).toBeDisabled())
    expect(screen.getByLabelText('Day')).toHaveValue('2026-12-08')

    await userEvent.click(screen.getByRole('button', { name: 'Previous day, Dec 7' }))
    await waitFor(() => expect(router.state.location.pathname).toBe('/gauging/bat-1/2026-12-07'))
    fireEvent.change(await screen.findByLabelText('Day'), { target: { value: '2026-11-15' } })
    await waitFor(() => expect(router.state.location.pathname).toBe('/gauging/bat-1/2026-11-15'))

    // A day after today is not gone to.
    fireEvent.change(await screen.findByLabelText('Day'), { target: { value: '2026-12-25' } })
    expect(router.state.location.pathname).toBe('/gauging/bat-1/2026-11-15')
  })

  it('does not open a day after today or something that is not a date', async () => {
    const state = answer()
    const first = renderWithProviders(<SheetPage />, { ...gaugingGranted, ...at('2026-12-09') })
    expect(await screen.findByText(/A day after today cannot be gauged yet\./)).toBeInTheDocument()
    expect(screen.getByRole('link', { name: "Open today's sheet" })).toHaveAttribute('href', '/gauging/bat-1/2026-12-08')
    first.unmount()

    renderWithProviders(<SheetPage />, { ...gaugingGranted, ...at('last-tuesday') })
    expect(await screen.findByText(/That is not a date\./)).toBeInTheDocument()
    expect(state.reads).toEqual([])
  })

  it('hides entry without the enter permission', async () => {
    answer(savedDay({ canChange: false }))
    renderWithProviders(<SheetPage />, { ...viewOnly, ...at() })
    await screen.findByRole('heading', { name: 'Mesa Verde Central' })

    expect(screen.getByText('You can read this sheet but not change it.')).toBeInTheDocument()
    expect(cell('Tank 1 height')).toHaveAttribute('readonly')
    expect(screen.queryByRole('button', { name: 'Save' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Add a run ticket' })).not.toBeInTheDocument()
    expect(day('Oil').getByText('81.83', { selector: 'p' })).toBeInTheDocument()
  })

  it('offers direct entry alone for a battery with no tanks or meters', async () => {
    const state = answer(sheet({ tanks: [], meters: [], previousProduction: null }))
    server.use(
      http.post('*/api/app/gauging/bat-1/save-sheet', async ({ request }) => {
        state.saves.push((await request.json()) as SaveSheetInput)
        return HttpResponse.json(sheet({ tanks: [], meters: [], direct: { oil: 23, water: 5, gas: 310, comments: null }, production: production({ oil: 23, oilDirect: 23, water: 5, waterDirect: 5, gas: 310, gasDirect: 310 }) }))
      }),
    )
    renderWithProviders(<SheetPage />, { ...gaugingGranted, ...at() })
    await screen.findByRole('heading', { name: 'Mesa Verde Central' })

    expect(screen.getByText('This battery has no tanks. Its day is typed under Direct entry.')).toBeInTheDocument()
    expect(screen.queryByRole('region', { name: 'Meters' })).not.toBeInTheDocument()
    expect(screen.queryByRole('region', { name: 'Run tickets' })).not.toBeInTheDocument()
    await userEvent.type(cell('Direct oil'), '23')
    await userEvent.type(cell('Direct water'), '5')
    await userEvent.type(cell('Direct gas'), '310')
    expect(partsOf('Gas')).toEqual(['Meters=0.00', '+ Direct entry=310.00', 'Gas=310.00'])
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(state.saves).toHaveLength(1))
    expect(state.saves[0]).toEqual({ date: '2026-12-08', version: 'v1', gauges: [], readings: [], tickets: [], direct: { oil: 23, water: 5, gas: 310, comments: null } })
    expect(await screen.findByText('Saved.')).toBeInTheDocument()
    expect(cell('Direct gas')).toHaveValue('310')
  })

  it('shows what went wrong when the sheet cannot be read', async () => {
    server.use(http.get('*/api/app/gauging/bat-1/sheet', () => HttpResponse.json({ error: { message: 'There is no such battery.' } }, { status: 404 })))
    renderWithProviders(<SheetPage />, { ...gaugingGranted, ...at() })
    expect(await screen.findByRole('alert')).toHaveTextContent('There is no such battery.')
    expect(screen.getByRole('link', { name: '← Gauging' })).toBeInTheDocument()
  })
})
