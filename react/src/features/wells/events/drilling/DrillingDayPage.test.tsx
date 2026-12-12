import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { refusal } from '@/features/setup/testData'
import { renderWithProviders } from '@/test/render'
import { canAll, viewOnly } from '../../testData'
import { seeCosts } from '../costs/testData'
import { DrillingDayPage } from './DrillingDayPage'
import { answerDrilling, drillingDay, drillingJob, withoutCosts } from './testData'

const at = { route: '/wells/well-1/events/ev-9/days/day-5' }
const granted = (...sets: { grantedPolicies: object }[] | object[]) => ({
  grantedPolicies: Object.assign({}, ...sets.map((x) => ('grantedPolicies' in x ? x.grantedPolicies : x))) as Record<string, boolean>,
})
const closed = () => waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
const rowsOf = (table: HTMLElement) => within(table).getAllByRole('row').map((x) => within(x).queryAllByRole('cell').map((c) => c.textContent))
const factsOf = (region: HTMLElement) => within(region).getAllByRole('term').map((x) => `${x.textContent}: ${x.nextElementSibling?.textContent}`)

describe('A drilling day', () => {
  it('is headed as the morning report and shows the day, the mud check, the time log and the bits', async () => {
    answerDrilling(drillingJob(), drillingDay(withoutCosts))
    renderWithProviders(<DrillingDayPage />, { ...viewOnly, ...at })

    expect(await screen.findByRole('heading', { level: 2, name: 'Report 5 · Mar 6, 2026' })).toBeInTheDocument()
    expect(screen.getByText('Mesa Verde Unit # 9 · Drill new well')).toHaveAttribute('href', '/wells/well-1/events/ev-9')
    expect(screen.getByText('Rig 14 · Llano Drilling · Supervisor R. Castellanos · Day starts 6:00 AM')).toBeInTheDocument()

    expect(factsOf(screen.getByRole('region', { name: 'The day' }))).toEqual([
      'Depth: 5,120 ft', 'True vertical depth: 5,118 ft', 'Made today: 1,660 ft', 'Present operations: Drilling 7-7/8 in hole at 5,120 ft',
      'Summary: Drilled 3,460 to 5,120 ft with one survey and a rig service. No losses.', 'Comments: Shale shaker screens changed to 140 mesh.',
    ])
    expect(factsOf(screen.getByRole('region', { name: 'Mud check' }))).toEqual([
      'Type: Fresh water gel', 'Weight: 9.2 lb/gal', 'Viscosity: 38 s/qt', 'Plastic viscosity: 9', 'Yield point: 12', 'Water loss: 9.5 mL', 'Chlorides: 1,800 mg/L', 'Solids: 5.5%',
    ])

    const log = screen.getByRole('region', { name: 'Time log' })
    expect(within(log).getByText('24.0 hours')).toBeInTheDocument()
    const lines = rowsOf(within(log).getByRole('table')).slice(1)
    expect(lines[0]).toEqual(['6:00 AM', '2:30 PM', '8.50', 'Drilling', 'Drill 7-7/8 in hole 3,460 to 4,210 ft', '4,210'])
    expect(lines[4]).toEqual(['11:30 PM', '5:30 AMnext day', '6.00', 'Drilling', 'Drill 4,790 to 5,120 ft', '5,120'])
    expect(lines[6]).toEqual(['Total', '24.00', ''])

    expect(rowsOf(within(screen.getByRole('region', { name: 'Bits that ran' })).getByRole('table'))[1]).toEqual([
      '2 · 7.875 in PDC', '22.5', '1,660', '28', '65', '120', '43.5', '3,270',
    ])

    // Read only, and no money.
    expect(screen.queryByRole('region', { name: 'Costs today' })).not.toBeInTheDocument()
    expect(document.body.textContent).not.toMatch(/\$/)
    for (const name of ['Edit', 'Add a line', 'Add a bit run']) {
      expect(screen.queryByRole('button', { name })).not.toBeInTheDocument()
    }
    expect(screen.getByRole('button', { name: 'Print' })).toBeInTheDocument()
  })

  it('moves to the day before and after', async () => {
    const { asked } = answerDrilling()
    const { router } = renderWithProviders(<DrillingDayPage />, { ...viewOnly, ...at })

    const previous = await screen.findByRole('link', { name: 'Previous' })
    expect(previous).toHaveAttribute('href', '/wells/well-1/events/ev-9/days/day-4')
    expect(screen.getByRole('link', { name: 'Next' })).toHaveAttribute('href', '/wells/well-1/events/ev-9/days/day-6')
    await userEvent.click(previous)
    await waitFor(() => expect(router.state.location.pathname).toBe('/wells/well-1/events/ev-9/days/day-4'))
    expect(asked).toContain('day day-5')
  })

  it('has no link past the first and last day', async () => {
    answerDrilling(drillingJob(), drillingDay({ previousDayId: null, nextDayId: null }))
    renderWithProviders(<DrillingDayPage />, { ...viewOnly, ...at })

    await screen.findByRole('heading', { level: 2, name: /Report 5/ })
    expect(screen.queryByRole('link', { name: 'Previous' })).not.toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Next' })).not.toBeInTheDocument()
  })

  it('shows the day\'s costs and the cost to date to a holder of Job costs', async () => {
    answerDrilling()
    renderWithProviders(<DrillingDayPage />, { ...granted(viewOnly, seeCosts), ...at })

    const costs = await screen.findByRole('region', { name: 'Costs today' })
    const rows = rowsOf(within(costs).getByRole('table')).slice(1)
    expect(rows[3]).toEqual(['Rig day rate', 'Llano Drilling', '18,500.00'])
    expect(rows.slice(-2)).toEqual([['Today', '$26,970.00'], ['To date', '$202,120.00']])
    expect(within(costs).getByRole('link', { name: "Change on the job's Costs card" })).toHaveAttribute('href', '/wells/well-1/events/ev-9')
  })

  it('adds a line from the time it ended, saying what that means before it is saved', async () => {
    const { sent } = answerDrilling(drillingJob(), drillingDay({ lines: drillingDay().lines.slice(0, 4), logHours: 17.5 }))
    renderWithProviders(<DrillingDayPage />, { ...canAll, ...at })

    await userEvent.click(await screen.findByRole('button', { name: 'Add a line' }))
    const dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByText('Report 5 · day starts 6:00 AM · last line ends 11:30 PM')).toBeInTheDocument()
    // Only active operations are offered.
    expect(within(within(dialog).getByLabelText('Operation')).getAllByRole('option').map((x) => x.textContent)).toEqual(['', 'Rig up and rig down', 'Drilling', 'Tripping'])

    await userEvent.type(within(dialog).getByLabelText('To'), '05:30')
    expect(within(dialog).getByText('Next day · 6.00 hours')).toBeInTheDocument()
    await userEvent.selectOptions(within(dialog).getByLabelText('Operation'), 'Drilling')
    await userEvent.type(within(dialog).getByLabelText('Description'), ' Drill 4,790 to 5,120 ft ')
    await userEvent.type(within(dialog).getByLabelText('Depth (ft)'), '5120')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await closed()
    expect(sent).toEqual([
      { method: 'POST', path: 'ev-9/line/day-5', body: { to: '05:30:00', operationId: 'op-Drilling', description: 'Drill 4,790 to 5,120 ft', depth: 5120 } },
    ])
  })

  it('edits and deletes a line, and shows a refusal in the dialog', async () => {
    let refuse = false
    const { sent } = answerDrilling(drillingJob(), drillingDay(), () => (refuse ? refusal('WellStrap:Drilling:SameEndTime', 'Another line of this day already ends at that time.') : (undefined as never)))
    renderWithProviders(<DrillingDayPage />, { ...canAll, ...at })

    await userEvent.click(await screen.findByRole('button', { name: 'Edit the line ending 3:00 PM' }))
    let dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByLabelText('To')).toHaveValue('15:00')
    expect(within(dialog).getByLabelText('Operation')).toHaveValue('op-Surveying')
    refuse = true
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    expect(await within(dialog).findByText('Another line of this day already ends at that time.')).toBeInTheDocument()
    expect(sent[0]).toMatchObject({ method: 'PUT', path: 'ev-9/line/line-2' })

    refuse = false
    await userEvent.click(within(dialog).getByRole('button', { name: 'Cancel' }))
    await closed()
    await userEvent.click(screen.getByRole('button', { name: 'Delete the line ending 3:00 PM' }))
    dialog = await screen.findByRole('dialog')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Delete' }))
    await closed()
    expect(sent[1]).toEqual({ method: 'DELETE', path: 'ev-9/line/line-2', body: undefined })
  })

  it('says which zone the day\'s start time is in', async () => {
    answerDrilling()
    renderWithProviders(<DrillingDayPage />, { ...canAll, ...at, timeZone: 'America/Denver' })

    await userEvent.click(await screen.findByRole('button', { name: 'Edit' }))
    const dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByText(/Lines keep their clock times when it moves\. Mountain time \(Denver\)\./)).toBeInTheDocument()
  })

  it('saves the day\'s figures and mud check', async () => {
    const { sent } = answerDrilling()
    renderWithProviders(<DrillingDayPage />, { ...canAll, ...at })

    await userEvent.click(await screen.findByRole('button', { name: 'Edit' }))
    const dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByLabelText('Day starts')).toHaveValue('06:00')
    const depth = within(dialog).getByLabelText('Depth (ft)')
    await userEvent.clear(depth)
    await userEvent.type(depth, '5130')
    await userEvent.clear(within(dialog).getByLabelText('Chlorides (mg/L)'))
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await closed()
    expect(sent).toEqual([{
      method: 'PUT', path: 'ev-9/day/day-5',
      body: {
        startTime: '06:00:00', depth: 5130, trueVerticalDepth: 5118, presentOperations: 'Drilling 7-7/8 in hole at 5,120 ft', mudType: 'Fresh water gel',
        mudWeight: 9.2, viscosity: 38, plasticViscosity: 9, yieldPoint: 12, waterLoss: 9.5, chlorides: null, solids: 5.5,
        comments: 'Shale shaker screens changed to 140 mesh.',
      },
    }])
  })

  it('adds what a bit did, offering only bits that have no line for the day', async () => {
    const { sent } = answerDrilling()
    renderWithProviders(<DrillingDayPage />, { ...canAll, ...at })

    await userEvent.click(await screen.findByRole('button', { name: 'Add a bit run' }))
    const dialog = await screen.findByRole('dialog')
    expect(within(within(dialog).getByLabelText('Bit')).getAllByRole('option').map((x) => x.textContent)).toEqual(['', '1 · 12.25 in Tricone', '3 · 7.875 in PDC'])
    await userEvent.selectOptions(within(dialog).getByLabelText('Bit'), 'bit-3')
    await userEvent.type(within(dialog).getByLabelText('Hours'), '1.5')
    await userEvent.type(within(dialog).getByLabelText('Feet'), '40')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await closed()
    expect(sent).toEqual([
      { method: 'POST', path: 'ev-9/run/day-5', body: { bitId: 'bit-3', hours: 1.5, feet: 40, weightOnBit: null, rotaryRpm: null, motorRpm: null } },
    ])

    await userEvent.click(screen.getByRole('button', { name: 'Delete the run of bit 2' }))
    await userEvent.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Delete' }))
    await closed()
    expect(sent[1]).toEqual({ method: 'DELETE', path: 'ev-9/run/run-1', body: undefined })
  })

  it('says so when the day is not there', async () => {
    const { server } = await import('@/test/server')
    const { http, HttpResponse } = await import('msw')
    server.use(http.get('*/api/app/drilling/:id/day/:dayId', () => HttpResponse.json({ error: { message: 'Not found' } }, { status: 404 })))
    renderWithProviders(<DrillingDayPage />, { ...viewOnly, ...at })

    expect(await screen.findByText('This day was not found. It may have been deleted.')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: '← The job' })).toHaveAttribute('href', '/wells/well-1/events/ev-9')
  })
})
