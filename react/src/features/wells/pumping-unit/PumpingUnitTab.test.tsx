import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { renderWithProviders } from '@/test/render'
import { canEdit, fieldEntry, viewOnly } from '../testData'
import { PumpingUnitTab } from './PumpingUnitTab'
import { answerUnits, unit, view } from './testData'

const at = { route: '/wells/well-1/pumping-unit' }
const pairs = (card: HTMLElement) => within(card).getAllByRole('term').map((term) => [term.textContent, term.nextElementSibling?.textContent])

describe('PumpingUnitTab', () => {
  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['Date'] })
    vi.setSystemTime(new Date('2026-12-11T15:00:00Z'))
  })
  afterEach(() => vi.useRealTimers())

  it('shows the unit that stands: its speeds, the unit, the motor and drive, and the counterweights', async () => {
    answerUnits()
    renderWithProviders(<PumpingUnitTab />, { ...viewOnly, ...at })

    const section = await screen.findByRole('region', { name: 'San Andres' })
    expect(within(section).getByText('Due Jan 18, 2027')).toBeInTheDocument()
    const speeds = within(section).getByRole('list', { name: 'Speed and stroke' })
    expect(within(speeds).getAllByRole('listitem').map((x) => x.textContent)).toEqual([
      'Expected from sheaves and gear ratio8.4 spm1,170 rpm × 7.5 in ÷ (36 in × 28.9)',
      'Last inspected, Jan 18, 20268.3 spm86 in stroke',
      'Last well test, Nov 2, 20268.5 spm86 in stroke',
      'Stroke in use86 inof 54, 64, 74 and 86',
    ])

    expect(pairs(within(section).getByRole('group', { name: 'Unit' }))).toEqual([
      ['Set on', 'Mar 4, 2019'], ['Maker', 'Halvorsen'], ['Type', 'Conventional'], ['Designation', 'C-228D-213-86'], ['Peak torque', '228 thousand in-lb'],
      ['Structure', '213 hundred lb'], ['Maximum stroke', '86 in'], ['Gear ratio', '28.9'], ['Rotation', 'Clockwise'], ['Counterbalance', 'Crank'],
      ['Serial no.', 'HV-40711'], ['Gearbox serial', 'G-22190'], ['Year built', '2011'],
    ])
    expect(pairs(within(section).getByRole('group', { name: 'Motor and drive' }))).toEqual([
      ['Kind', 'Electric'], ['Maker', 'Ridgeline'], ['Horsepower', '30'], ['Speed', '1,170 rpm'], ['Frame', '326T'], ['Serial no.', 'RL-88213'], ['Motor sheave', '7.5 in'],
      ['Unit sheave', '36 in'], ['Belts', '4 × C-158'],
    ])
    const weights = within(section).getByRole('table', { name: 'Counterweights' })
    expect(within(weights).getAllByRole('row').slice(1).map((row) => within(row).getAllByRole('cell').map((x) => x.textContent))).toEqual([
      ['Lead, left', '3CRO', '2 × 3BS', '6'], ['Lead, right', '3CRO', '2 × 3BS', '6'], ['Lag, left', '3CRO', '', '9.5'], ['Lag, right', '', '', ''],
    ])
    // Looking is all a viewer does.
    expect(screen.queryByRole('button', { name: /Edit unit|Take off|Add an inspection|Add a pumping unit/ })).not.toBeInTheDocument()
  })

  it('lists inspections newest first with the worst grade and what was found', async () => {
    answerUnits()
    renderWithProviders(<PumpingUnitTab />, { ...viewOnly, ...at })

    const table = await screen.findByRole('table', { name: 'Inspections' })
    const rows = within(table).getAllByRole('row')
    expect(within(rows[0]).getAllByRole('columnheader').map((x) => x.textContent)).toEqual([
      'Date', 'By', 'spm', 'Stroke (in)', 'Running', 'Worst', 'Found Fair or Poor', 'Comments',
    ])
    expect(rows.slice(1).map((row) => within(row).getAllByRole('cell').map((x) => x.textContent))).toEqual([
      ['Jan 18, 2026', 'D. Ortiz, Llano Unit Service', '8.3', '86', 'Auto, 62%', 'Fair', 'Gearbox seals (Fair) · Belts and sheaves (Fair)', 'Slight weep at the slow-speed seal.'],
      ['Jan 9, 2025', 'D. Ortiz, Llano Unit Service', '8.4', '86', 'Auto, 58%', 'Good', '', 'Gear oil changed.'],
      ['Feb 2, 2024', 'M. Reyes', '7.1', '74', 'Hand', 'Poor', 'Tail bearing (Poor) · Brake (Fair)', 'Tail bearing noisy.'],
    ])
  })

  it('says overdue in red, and leaves out what is not known', async () => {
    answerUnits(view({
      current: unit({ due: '2025-08-02', daysOverdue: 496, expectedSpm: null, unitSheave: null, strokes: [], strokeInUse: null, inspections: [], motorKind: 2, beltCount: null, beltSize: null }),
      lastTest: null, earlier: [],
    }))
    renderWithProviders(<PumpingUnitTab />, { ...viewOnly, ...at })

    const badge = await screen.findByText('Overdue since Aug 2, 2025')
    expect(badge).toHaveClass('bg-red-100')
    expect(within(screen.getByRole('list', { name: 'Speed and stroke' })).getAllByRole('listitem').map((x) => x.textContent)).toEqual([
      'Expected from sheaves and gear ratio—Needs the motor speed, both sheaves and the gear ratio',
      'Last inspected—Never inspected',
      'Last well test—No test carries a speed or stroke',
      'Stroke in use—',
    ])
    expect(screen.getByText('This unit has not been inspected.')).toBeInTheDocument()
    expect(within(screen.getByRole('group', { name: 'Motor and drive' })).getByText('Gas engine')).toBeInTheDocument()
    expect(screen.queryByRole('region', { name: /Earlier units/ })).not.toBeInTheDocument()
  })

  it('lists earlier units closed, each opening to its own inspections', async () => {
    answerUnits()
    renderWithProviders(<PumpingUnitTab />, { ...viewOnly, ...at })

    const table = await screen.findByRole('table', { name: 'Earlier units' })
    const row = within(table).getAllByRole('row')[1]
    expect(within(row).getAllByRole('cell').slice(0, 5).map((x) => x.textContent)).toEqual(['Jun 12, 2008', 'Mar 3, 2019', 'Halvorsen C-160D-173-64', 'Ridgeline 20 hp', '1'])
    expect(screen.queryByText('May 5, 2015')).not.toBeInTheDocument()
    await userEvent.click(within(row).getByRole('button', { name: 'Open the unit set on Jun 12, 2008' }))
    const opened = screen.getByRole('region', { name: 'Halvorsen C-160D-173-64, Jun 12, 2008 to Mar 3, 2019' })
    expect(within(opened).getByText('May 5, 2015')).toBeInTheDocument()
    expect(within(opened).getByRole('group', { name: 'Unit' })).toBeInTheDocument()
  })

  it('offers a first unit on a completion that has none, and a section for each completion', async () => {
    answerUnits(view({}, [{ completionId: 'comp-2', completionName: 'Yeso', current: null, earlier: [], lastTest: null }]))
    renderWithProviders(<PumpingUnitTab />, { ...canEdit, ...at })

    const yeso = await screen.findByRole('region', { name: 'Yeso' })
    expect(within(yeso).getByText('No pumping unit is recorded on this completion.')).toBeInTheDocument()
    expect(within(yeso).getByRole('button', { name: 'Add a pumping unit' })).toBeInTheDocument()
    const first = screen.getByRole('region', { name: 'San Andres' })
    expect(within(first).queryByRole('button', { name: 'Add a pumping unit' })).not.toBeInTheDocument()
    for (const name of ['Take off', 'Edit unit', 'Add an inspection']) {
      expect(within(first).getByRole('button', { name })).toBeInTheDocument()
    }
    expect(within(first).getByRole('button', { name: 'Edit the inspection of Jan 18, 2026' })).toBeInTheDocument()
  })

  it('lets someone with field entry add and change inspections, and nothing else', async () => {
    answerUnits()
    renderWithProviders(<PumpingUnitTab />, { ...fieldEntry, ...at })

    const section = await screen.findByRole('region', { name: 'San Andres' })
    expect(within(section).getByRole('button', { name: 'Add an inspection' })).toBeInTheDocument()
    expect(within(section).getByRole('button', { name: 'Edit the inspection of Jan 18, 2026' })).toBeInTheDocument()
    expect(within(section).queryByRole('button', { name: /Take off|Edit unit/ })).not.toBeInTheDocument()

    await userEvent.click(within(section).getByRole('button', { name: 'Add an inspection' }))
    expect(await screen.findByRole('dialog', { name: 'Add an inspection' })).toBeInTheDocument()
  })
})
