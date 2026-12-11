import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { renderWithProviders } from '@/test/render'
import { canEdit } from '../testData'
import { PumpingUnitTab } from './PumpingUnitTab'
import { answerUnits, earlier, record, unit, view } from './testData'

const at = { route: '/wells/well-1/pumping-unit' }
const taken = view({ current: null, earlier: [unit({ takenOff: '2026-12-10', due: null }), earlier] })

describe('TakeOffDialog', () => {
  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['Date'] })
    vi.setSystemTime(new Date('2026-12-11T15:00:00Z'))
  })
  afterEach(() => vi.useRealTimers())

  it('takes the unit off on a date and leaves the completion with none', async () => {
    answerUnits()
    const sent = record('post', 'unit-1/take-off', taken)
    renderWithProviders(<PumpingUnitTab />, { ...canEdit, ...at })
    await userEvent.click(await screen.findByRole('button', { name: 'Take off' }))
    const dialog = await screen.findByRole('dialog', { name: 'Take off the pumping unit' })
    expect(within(dialog).getByLabelText('Taken off')).toHaveValue('2026-12-11')
    await userEvent.clear(within(dialog).getByLabelText('Taken off'))
    await userEvent.type(within(dialog).getByLabelText('Taken off'), '2026-12-10')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Take off' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(sent).toEqual([{ takenOff: '2026-12-10' }])
    expect(await screen.findByText('No pumping unit is recorded on this completion.')).toBeInTheDocument()
    expect(within(screen.getByRole('table', { name: 'Earlier units' })).getAllByRole('row')).toHaveLength(3)
  })

  it('can start a new unit from the old one\'s motor and drive, set on the next day', async () => {
    answerUnits()
    record('post', 'unit-1/take-off', taken)
    renderWithProviders(<PumpingUnitTab />, { ...canEdit, ...at })
    await userEvent.click(await screen.findByRole('button', { name: 'Take off' }))
    const dialog = await screen.findByRole('dialog', { name: 'Take off the pumping unit' })
    await userEvent.clear(within(dialog).getByLabelText('Taken off'))
    await userEvent.type(within(dialog).getByLabelText('Taken off'), '2026-12-10')
    await userEvent.click(within(dialog).getByLabelText("Start a new unit from this one's motor and drive"))
    await userEvent.click(within(dialog).getByRole('button', { name: 'Take off' }))

    const next = await screen.findByRole('dialog', { name: 'Add a pumping unit' })
    expect(within(next).getByLabelText('Set on')).toHaveValue('2026-12-11')
    expect(within(next).getByLabelText('Motor maker')).toHaveValue('Ridgeline')
    expect(within(next).getByLabelText('Speed (rpm)')).toHaveValue('1170')
    expect(within(next).getByLabelText('Motor sheave (in)')).toHaveValue('7.5')
    expect(within(next).getByLabelText('Belt size')).toHaveValue('C-158')
    // The unit itself is the new one's to describe.
    expect(within(next).getByLabelText('Maker')).toHaveValue('')
    expect(within(next).getByLabelText('Designation')).toHaveValue('')
    expect(within(next).getByLabelText('Unit sheave (in)')).toHaveValue('')
  })
})
