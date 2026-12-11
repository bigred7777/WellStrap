import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import type { BatteryEquipment } from '@/features/gauging/api'
import { equipment, equipmentGranted, tank } from '@/features/gauging/testData'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { BatteryEquipmentPage } from './BatteryEquipmentPage'
import { answerLists, operator, refusal } from './testData'

const at = { route: '/setup/batteries/bat-1' }
const base = '*/api/app/battery-equipment/bat-1'

/** Answers the page's reads; the battery can be swapped by the test as it "saves". */
function answer(initial: BatteryEquipment = equipment()) {
  const state = { battery: initial }
  answerLists()
  server.use(
    http.get('*/api/app/operators', () => HttpResponse.json({ items: [operator(1)] })),
    http.get(base, () => HttpResponse.json(state.battery)),
  )
  return state
}

describe('BatteryEquipmentPage', () => {
  it('lists tanks and meters with their settings', async () => {
    answer()
    renderWithProviders(<BatteryEquipmentPage />, { ...equipmentGranted, ...at })

    expect(await screen.findByRole('heading', { name: 'Mesa Verde Central' })).toBeInTheDocument()
    expect(screen.getByText('Operator 1 · Route A · Active')).toBeInTheDocument()

    const tanks = within(screen.getByRole('region', { name: 'Tanks' }))
    const rows = tanks.getAllByRole('row').slice(1).map((x) => within(x).getAllByRole('cell').slice(0, 6).map((c) => c.textContent))
    expect(rows).toEqual([
      ['1', 'Oil', '500', '1.67', 'Strap table of Oct 24, 2026 (2 tables)', 'Active'],
      ['2', 'Oil', '500', '1.67', 'Barrels per inch', 'Active'],
      ['Water', 'Water', '300', '1.67', 'Barrels per inch', 'Active'],
      ['3', 'Oil', '210', '1.17', 'Barrels per inch', 'Inactive'],
    ])

    const meters = within(screen.getByRole('region', { name: 'Meters' }))
    expect(meters.getAllByRole('row').slice(1).map((x) => within(x).getAllByRole('cell').slice(0, 5).map((c) => c.textContent))).toEqual([
      ['Gas sales', 'Gas', 'Counted', 'Orifice', 'Active'],
      ['Lease use', 'Gas', 'Not counted', 'Turbine', 'Active'],
    ])
    expect(screen.getByRole('link', { name: '← Batteries' })).toHaveAttribute('href', '/setup/batteries')
  })

  it('says how a battery without tanks is entered', async () => {
    answer(equipment({ tanks: [], meters: [], routeName: null }))
    renderWithProviders(<BatteryEquipmentPage />, { ...equipmentGranted, ...at })

    expect(await screen.findByText(/A battery without tanks is entered by typing its oil, water and gas/)).toBeInTheDocument()
    expect(screen.getByText('No meters.')).toBeInTheDocument()
    expect(screen.getByText('Operator 1 · No route · Active')).toBeInTheDocument()
  })

  it('adds and edits a tank, and shows a name refusal beside the name', async () => {
    const state = answer()
    const posted: unknown[] = []
    const put: unknown[] = []
    let refuse = true
    server.use(
      http.post(`${base}/tank`, async ({ request }) => {
        posted.push(await request.json())
        if (refuse) {
          refuse = false
          return refusal('WellStrap:Gauging:TankNameInUse', "This battery already has a tank named '2'.")
        }

        state.battery = { ...state.battery, tanks: [...state.battery.tanks, tank('4', { sortOrder: 50 })] }
        return HttpResponse.json(state.battery)
      }),
      http.put(`${base}/tank/tank-2`, async ({ request }) => {
        put.push(await request.json())
        state.battery = { ...state.battery, tanks: state.battery.tanks.map((x) => (x.id === 'tank-2' ? { ...x, barrelsPerInch: 1.7, isActive: false } : x)) }
        return HttpResponse.json(state.battery)
      }),
    )
    renderWithProviders(<BatteryEquipmentPage />, { ...equipmentGranted, ...at })

    await userEvent.click(await screen.findByRole('button', { name: 'Add a tank' }))
    let dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByText('Mesa Verde Central')).toBeInTheDocument()
    expect(within(dialog).queryByRole('button', { name: 'Delete' })).not.toBeInTheDocument()
    // A new tank lands after the others.
    expect(within(dialog).getByLabelText('Order on the sheet')).toHaveValue('50')
    await userEvent.type(within(dialog).getByLabelText('Name'), '2')
    await userEvent.type(within(dialog).getByLabelText('Capacity (bbl)'), '400')
    await userEvent.type(within(dialog).getByLabelText('Barrels per inch'), '1.67')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))

    const alert = await within(dialog).findByRole('alert')
    expect(alert).toHaveTextContent("This battery already has a tank named '2'.")
    expect(within(dialog).getAllByRole('alert')).toHaveLength(1)
    await userEvent.clear(within(dialog).getByLabelText('Name'))
    await userEvent.type(within(dialog).getByLabelText('Name'), ' 4 ')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(posted[1]).toEqual({
      name: '4', product: 1, nominalCapacity: 400, barrelsPerInch: 1.67, usesStrapTable: false, isActive: true, sortOrder: 50, comments: null,
    })
    expect(await screen.findByRole('button', { name: 'Edit tank 4' })).toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: 'Edit tank 2' }))
    dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByLabelText('Name')).toHaveValue('2')
    const factor = within(dialog).getByLabelText('Barrels per inch')
    await userEvent.clear(factor)
    await userEvent.type(factor, '1.7')
    await userEvent.selectOptions(within(dialog).getByLabelText('Holds'), 'Water')
    await userEvent.click(within(dialog).getByLabelText(/^Active/))
    await userEvent.click(within(dialog).getByLabelText('Use the strap table when one is in force'))
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(put).toEqual([
      { name: '2', product: 2, nominalCapacity: 500, barrelsPerInch: 1.7, usesStrapTable: true, isActive: false, sortOrder: 20, comments: null },
    ])
  })

  it('takes strap rows pasted from a spreadsheet and shows them before saving', async () => {
    const state = answer()
    const posted: unknown[] = []
    server.use(
      http.post(`${base}/save-strap-table/tank-2`, async ({ request }) => {
        const body = (await request.json()) as { effectiveDate: string; rows: { height: number; barrels: number; barrelsPerInch: number }[] }
        posted.push(body)
        state.battery = {
          ...state.battery,
          tanks: state.battery.tanks.map((x) => (x.id === 'tank-2' ? { ...x, strapTables: [{ id: 'strap-new', ...body }] } : x)),
        }
        return HttpResponse.json(state.battery)
      }),
    )
    renderWithProviders(<BatteryEquipmentPage />, { ...equipmentGranted, ...at })

    await userEvent.click(await screen.findByRole('button', { name: 'Strap tables of tank 2' }))
    const dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByText('None yet.')).toBeInTheDocument()
    expect(within(dialog).getByText(/This tank is set to use its barrels per inch/)).toBeInTheDocument()
    const save = within(dialog).getByRole('button', { name: 'Save table' })
    expect(save).toBeDisabled()

    await userEvent.click(within(dialog).getByLabelText(/Paste rows/))
    await userEvent.paste('1-0\t19.80\t1.65\n48, 79.6, 1.66\n8-0.5\t160.75\t1.67\n')
    const understood = within(within(dialog).getByRole('table', { name: 'Rows as understood' }))
    expect(understood.getAllByRole('row').slice(1).map((x) => within(x).getAllByRole('cell').map((c) => c.textContent))).toEqual([
      [`1' 0"`, '19.80', '1.65'],
      [`4' 0"`, '79.60', '1.66'],
      [`8' 0 1/2"`, '160.75', '1.67'],
    ])

    // Good rows, but no date yet.
    expect(save).toBeDisabled()
    await userEvent.type(within(dialog).getByLabelText('In force from'), '2026-11-01')
    expect(save).toBeEnabled()
    await userEvent.click(save)

    await within(dialog).findByRole('button', { name: /From Nov 1, 2026/ })
    expect(posted).toEqual([
      {
        effectiveDate: '2026-11-01',
        rows: [
          { height: 12, barrels: 19.8, barrelsPerInch: 1.65 },
          { height: 48, barrels: 79.6, barrelsPerInch: 1.66 },
          { height: 96.5, barrels: 160.75, barrelsPerInch: 1.67 },
        ],
      },
    ])
    expect(within(dialog).getByRole('button', { name: /From Nov 1, 2026/ })).toHaveAttribute('aria-pressed', 'true')
  })

  it('refuses pasted rows that are out of order, saying which row', async () => {
    answer()
    renderWithProviders(<BatteryEquipmentPage />, { ...equipmentGranted, ...at })

    await userEvent.click(await screen.findByRole('button', { name: 'Strap tables of tank 1' }))
    const dialog = await screen.findByRole('dialog')

    // It opens on the table in force, with its rows as text.
    expect(within(dialog).getByRole('button', { name: /From Oct 24, 2026/ })).toHaveAttribute('aria-pressed', 'true')
    expect(within(dialog).getByLabelText('In force from')).toHaveValue('2026-10-24')
    const rows = within(dialog).getByLabelText(/Paste rows/)
    expect(rows).toHaveValue('1-0\t19.80\t1.65\n4-0\t79.60\t1.66')
    expect(within(dialog).getByRole('button', { name: 'Save table' })).toBeEnabled()

    await userEvent.type(rows, '\n3-0\t59.70\t1.66\nrubbish')
    expect(within(dialog).getAllByRole('alert').map((x) => x.textContent)).toEqual([
      'Row 3 is not higher than the row before it. Heights must go up from row to row.',
      'Row 4 needs three columns: height, barrels, barrels per inch.',
    ])
    expect(within(dialog).getByRole('button', { name: 'Save table' })).toBeDisabled()

    // The other table, and an empty one for a new date.
    await userEvent.click(within(dialog).getByRole('button', { name: /From Jan 1, 2026/ }))
    expect(rows).toHaveValue('1-0\t19.80\t1.65')
    await userEvent.click(within(dialog).getByRole('button', { name: 'New table from a date' }))
    expect(rows).toHaveValue('')
    expect(within(dialog).getByLabelText('In force from')).toHaveValue('')
    expect(within(dialog).queryByRole('button', { name: 'Delete this table' })).not.toBeInTheDocument()
  })

  it('deletes a strap table and shows the one that is left', async () => {
    const state = answer()
    const deleted: string[] = []
    server.use(
      http.delete(`${base}/strap-table/:tableId`, ({ params }) => {
        deleted.push(String(params.tableId))
        state.battery = {
          ...state.battery,
          tanks: state.battery.tanks.map((x) => (x.id === 'tank-1' ? { ...x, strapTables: x.strapTables.filter((t) => t.id !== params.tableId) } : x)),
        }
        return HttpResponse.json(state.battery)
      }),
    )
    renderWithProviders(<BatteryEquipmentPage />, { ...equipmentGranted, ...at })

    await userEvent.click(await screen.findByRole('button', { name: 'Strap tables of tank 1' }))
    const dialog = await screen.findByRole('dialog')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Delete this table' }))

    await waitFor(() => expect(within(dialog).queryByRole('button', { name: /From Oct 24, 2026/ })).not.toBeInTheDocument())
    expect(deleted).toEqual(['strap-2'])
    expect(within(dialog).getByRole('button', { name: /From Jan 1, 2026/ })).toHaveAttribute('aria-pressed', 'true')
    expect(within(dialog).getByLabelText(/Paste rows/)).toHaveValue('1-0\t19.80\t1.65')
  })

  it('adds a meter with product, counts and type', async () => {
    const state = answer()
    const posted: unknown[] = []
    server.use(
      http.post(`${base}/meter`, async ({ request }) => {
        posted.push(await request.json())
        return HttpResponse.json(state.battery)
      }),
    )
    renderWithProviders(<BatteryEquipmentPage />, { ...equipmentGranted, ...at })

    await userEvent.click(await screen.findByRole('button', { name: 'Add a meter' }))
    const dialog = await screen.findByRole('dialog')
    await userEvent.type(within(dialog).getByLabelText('Name'), 'Water to disposal')
    await userEvent.selectOptions(within(dialog).getByLabelText('Measures'), 'Water')
    await userEvent.selectOptions(within(dialog).getByLabelText('Type'), 'Turbine')
    await userEvent.selectOptions(within(dialog).getByLabelText("Toward the battery's production"), 'Deducted (taken away)')
    await userEvent.type(within(dialog).getByLabelText('Comments'), 'Behind the heater')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(posted).toEqual([
      { name: 'Water to disposal', product: 2, counts: 2, meterTypeId: 'item-9-2', isActive: true, sortOrder: 30, comments: 'Behind the heater' },
    ])
  })

  it('says a tank with entries cannot be deleted and offers to make it inactive', async () => {
    answer()
    let asked = 0
    server.use(
      http.delete(`${base}/tank/tank-2`, () => {
        asked += 1
        return refusal('WellStrap:Gauging:TankHasEntries', 'This tank has gauges or run tickets and cannot be deleted. Make it inactive instead.')
      }),
    )
    renderWithProviders(<BatteryEquipmentPage />, { ...equipmentGranted, ...at })

    await userEvent.click(await screen.findByRole('button', { name: 'Edit tank 2' }))
    const dialog = await screen.findByRole('dialog', { name: 'Edit tank 2' })
    await userEvent.click(within(dialog).getByRole('button', { name: 'Delete' }))
    const confirm = await screen.findByRole('dialog', { name: 'Delete tank 2?' })
    expect(asked).toBe(0)
    await userEvent.click(within(confirm).getByRole('button', { name: 'Delete' }))

    // The tank's dialog stays open with the reason, and the Active box is right there.
    const stillOpen = await screen.findByRole('dialog', { name: 'Edit tank 2' })
    expect(await within(stillOpen).findByRole('alert')).toHaveTextContent('Make it inactive instead.')
    expect(within(stillOpen).getByLabelText(/^Active/)).toBeChecked()
    expect(asked).toBe(1)
  })

  it('hides changes without the setup permission', async () => {
    answer(equipment({ closedThrough: '2026-11-30' }))
    renderWithProviders(<BatteryEquipmentPage />, { grantedPolicies: { 'WellStrap.Wells': true }, ...at })

    await screen.findByRole('heading', { name: 'Mesa Verde Central' })
    expect(screen.getByText('Gas sales')).toBeInTheDocument()
    for (const name of ['Edit battery', 'Add a tank', 'Add a meter', 'Edit tank 1', 'Strap tables of tank 1', 'Edit Gas sales', 'Recalculate this battery', 'Save']) {
      expect(screen.queryByRole('button', { name })).not.toBeInTheDocument()
    }

    // Closing is told, not offered.
    expect(screen.getByText(/Closed through Nov 30, 2026\./)).toBeInTheDocument()
    expect(screen.queryByLabelText('Closed through')).not.toBeInTheDocument()
  })

  it('edits the battery itself from its page', async () => {
    answer()
    const put: unknown[] = []
    server.use(
      http.put('*/api/app/batteries/bat-1', async ({ request }) => {
        put.push(await request.json())
        return HttpResponse.json({})
      }),
    )
    renderWithProviders(<BatteryEquipmentPage />, { ...equipmentGranted, ...at })

    await userEvent.click(await screen.findByRole('button', { name: 'Edit battery' }))
    const dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByLabelText('Route')).toHaveValue('item-6-1')
    await userEvent.selectOptions(within(dialog).getByLabelText('Route'), 'Route B')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(put).toEqual([
      // The permit it already has goes back with the rest: the save keeps what it is sent.
      { operatorId: 'op-1', name: 'Mesa Verde Central', isActive: true, routeId: 'item-6-2', latitude: null, longitude: null, comminglePermit: '00417', comments: null },
    ])
  })

  it('sets and clears "closed through" with the close permission, and hides it without', async () => {
    const state = answer()
    const posted: unknown[] = []
    let refuse = true
    server.use(
      http.post('*/api/app/gauging/bat-1/close', async ({ request }) => {
        const body = (await request.json()) as { closedThrough: string | null }
        posted.push(body)
        if (refuse) {
          refuse = false
          return refusal('WellStrap:Gauging:CloseAfterToday', 'A battery cannot be closed through a date after today.')
        }

        state.battery = { ...state.battery, closedThrough: body.closedThrough }
        return HttpResponse.json({ batteryId: 'bat-1', closedThrough: body.closedThrough })
      }),
    )
    renderWithProviders(<BatteryEquipmentPage />, { ...equipmentGranted, ...at })

    // The section starts afresh when the date it shows changes, so it is looked up each time.
    const closing = () => within(screen.getByRole('region', { name: 'Closing' }))
    await screen.findByRole('region', { name: 'Closing' })
    expect(closing().getByText(/Not closed\./)).toBeInTheDocument()
    expect(closing().getByRole('button', { name: 'Save' })).toBeDisabled()
    await userEvent.type(closing().getByLabelText('Closed through'), '2026-11-30')
    await userEvent.click(closing().getByRole('button', { name: 'Save' }))

    // It asks first, naming the date and the battery.
    let confirm = await screen.findByRole('dialog', { name: 'Close through Nov 30, 2026?' })
    expect(within(confirm).getByText(/Entries for Mesa Verde Central on or before that date/)).toBeInTheDocument()
    expect(posted).toEqual([])
    await userEvent.click(within(confirm).getByRole('button', { name: 'Close the period' }))
    expect(await closing().findByRole('alert')).toHaveTextContent('A battery cannot be closed through a date after today.')

    await userEvent.click(closing().getByRole('button', { name: 'Save' }))
    confirm = await screen.findByRole('dialog', { name: 'Close through Nov 30, 2026?' })
    await userEvent.click(within(confirm).getByRole('button', { name: 'Close the period' }))
    await waitFor(() => expect(closing().getByText(/Closed through Nov 30, 2026\./)).toBeInTheDocument())
    expect(closing().getByLabelText('Closed through')).toHaveValue('2026-11-30')

    // Emptying the date opens the battery again, without a question.
    await userEvent.clear(closing().getByLabelText('Closed through'))
    await userEvent.click(closing().getByRole('button', { name: 'Open the battery again' }))
    await waitFor(() => expect(closing().getByText(/Not closed\./)).toBeInTheDocument())
    expect(posted).toEqual([{ closedThrough: '2026-11-30' }, { closedThrough: '2026-11-30' }, { closedThrough: null }])
  })

  it('recalculates a battery after asking', async () => {
    answer()
    const results = [0, 3]
    let asked = 0
    server.use(
      http.post('*/api/app/gauging/bat-1/recalculate', () => {
        asked += 1
        return HttpResponse.json({ rowsChanged: results.shift() })
      }),
    )
    renderWithProviders(<BatteryEquipmentPage />, { ...equipmentGranted, ...at })

    const closing = within(await screen.findByRole('region', { name: 'Closing' }))
    await userEvent.click(closing.getByRole('button', { name: 'Recalculate this battery' }))
    const confirm = await screen.findByRole('dialog', { name: 'Recalculate Mesa Verde Central?' })
    expect(asked).toBe(0)
    await userEvent.click(within(confirm).getByRole('button', { name: 'Recalculate' }))
    expect(await closing.findByText('Recalculated. Nothing needed changing.')).toBeInTheDocument()

    await userEvent.click(closing.getByRole('button', { name: 'Recalculate this battery' }))
    await userEvent.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Recalculate' }))
    expect(await closing.findByText('Recalculated. 3 stored daily figures were put right.')).toBeInTheDocument()
    expect(asked).toBe(2)
  })
})
