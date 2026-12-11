import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http } from 'msw'
import { describe, expect, it } from 'vitest'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { refusal } from '@/features/setup/testData'
import { canEdit } from '../testData'
import { PumpingUnitTab } from './PumpingUnitTab'
import { answerUnits, record, view } from './testData'

const at = { route: '/wells/well-1/pumping-unit' }
const closed = () => waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())

async function openNew() {
  answerUnits(view({ current: null, earlier: [] }))
  renderWithProviders(<PumpingUnitTab />, { ...canEdit, ...at })
  await userEvent.click(await screen.findByRole('button', { name: 'Add a pumping unit' }))
  return screen.findByRole('dialog', { name: 'Add a pumping unit' })
}

describe('UnitDialog', () => {
  it('adds a unit with only a set-on date, sending nothing it was not given', async () => {
    const sent = record('post', 'well-1')
    const dialog = await openNew()
    expect(within(dialog).getByText('San Andres')).toBeInTheDocument()
    await userEvent.clear(within(dialog).getByLabelText('Set on'))
    await userEvent.type(within(dialog).getByLabelText('Set on'), '2019-03-04')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await closed()

    const none = { main: null, auxiliary: null, fromEnd: null }
    expect(sent).toEqual([{
      completionId: 'comp-1', setOn: '2019-03-04', takenOff: null, maker: null, type: null, designation: null, peakTorque: null, structureRating: null, maxStroke: null,
      strokes: [], strokeInUse: null, gearRatio: null, rotation: null, counterbalance: null, serialNumber: null, gearboxSerial: null, yearBuilt: null,
      counterweights: [none, none, none, none], motorKind: null, motorMaker: null, horsepower: null, motorRpm: null, motorFrame: null, motorSerial: null, motorSheave: null,
      unitSheave: null, beltCount: null, beltSize: null, comments: null,
    }])
  })

  it('fills the three ratings from a designation only where they are empty, and offers the strokes typed as the stroke in use', async () => {
    const sent = record('post', 'well-1')
    const dialog = await openNew()
    const field = (name: string) => within(dialog).getByLabelText(name)

    await userEvent.type(field('Structure (hundred lb)'), '200')
    await userEvent.type(field('Designation'), 'C-228D-213-86')
    await userEvent.tab()
    expect(field('Peak torque (thousand in-lb)')).toHaveValue('228')
    expect(field('Structure (hundred lb)')).toHaveValue('200')
    expect(field('Maximum stroke (in)')).toHaveValue('86')

    // With no strokes offered the stroke in use is typed; once some are, it is picked from them.
    expect(field('Stroke in use (in)')).toHaveAttribute('inputmode', 'decimal')
    await userEvent.type(field('Stroke lengths offered (in)'), '86, 54 64')
    const inUse = field('Stroke in use (in)')
    expect(within(inUse).getAllByRole('option').map((x) => x.textContent)).toEqual(['', '54', '64', '86'])
    await userEvent.selectOptions(inUse, '64')

    await userEvent.type(field('Maker'), 'Halvorsen')
    expect(field('Maker')).toHaveAttribute('list')
    expect(Array.from(document.querySelectorAll(`#${field('Maker').getAttribute('list')} option`)).map((x) => x.getAttribute('value'))).toEqual(['Halvorsen', 'Tamarack'])

    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await closed()
    expect(sent[0]).toMatchObject({ maker: 'Halvorsen', designation: 'C-228D-213-86', peakTorque: 228, structureRating: 200, maxStroke: 86, strokes: [54, 64, 86], strokeInUse: 64 })
  })

  it('shows the expected speed as the four figures are typed', async () => {
    const dialog = await openNew()
    const field = (name: string) => within(dialog).getByLabelText(name)
    expect(within(dialog).getByText('Needs the motor speed, both sheaves and the gear ratio.')).toBeInTheDocument()
    await userEvent.type(field('Gear ratio'), '28.9')
    await userEvent.type(field('Speed (rpm)'), '1170')
    await userEvent.type(field('Motor sheave (in)'), '7.5')
    await userEvent.type(field('Unit sheave (in)'), '36')
    expect(within(dialog).getByText('8.4 spm')).toBeInTheDocument()
  })

  it('edits the unit that stands, sending what it had, and shows a refusal beside its field', async () => {
    answerUnits()
    const sent: unknown[] = []
    server.use(
      http.put('*/api/app/pumping-units/unit-1', async ({ request }) => {
        sent.push(await request.json())
        return refusal('WellStrap:PumpingUnit:StrokeNotOffered', 'The stroke in use must be one of the stroke lengths the unit offers.')
      }),
    )
    renderWithProviders(<PumpingUnitTab />, { ...canEdit, ...at })
    await userEvent.click(await screen.findByRole('button', { name: 'Edit unit' }))
    const dialog = await screen.findByRole('dialog', { name: 'Edit pumping unit' })
    expect(within(dialog).getByLabelText('Stroke lengths offered (in)')).toHaveValue('54, 64, 74, 86')
    expect(within(dialog).getByLabelText('Lead, left: main')).toHaveValue('3CRO')
    expect(within(dialog).getByLabelText('Lag, left: from end (in)')).toHaveValue('9.5')
    expect(within(dialog).getByLabelText('Rotation')).toHaveValue('1')

    await userEvent.selectOptions(within(dialog).getByLabelText('Motor kind'), 'Gas engine')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    const message = await within(dialog).findByText('The stroke in use must be one of the stroke lengths the unit offers.')
    expect(within(dialog).getByLabelText('Stroke in use (in)').parentElement).toContainElement(message)
    expect(sent[0]).toMatchObject({
      completionId: 'comp-1', setOn: '2019-03-04', takenOff: null, strokes: [54, 64, 74, 86], strokeInUse: 86, gearRatio: 28.9, rotation: 1, counterbalance: 1, yearBuilt: 2011,
      motorKind: 2, horsepower: 30, motorRpm: 1170, motorSheave: 7.5, unitSheave: 36, beltCount: 4, beltSize: 'C-158',
      counterweights: [{ main: '3CRO', auxiliary: '2 × 3BS', fromEnd: 6 }, { main: '3CRO', auxiliary: '2 × 3BS', fromEnd: 6 }, { main: '3CRO', auxiliary: null, fromEnd: 9.5 }, { main: null, auxiliary: null, fromEnd: null }],
    })
  })

  it('deletes a unit with its inspections after asking', async () => {
    answerUnits()
    const sent = record('delete', 'unit-1', view({ current: null }))
    renderWithProviders(<PumpingUnitTab />, { ...canEdit, ...at })
    await userEvent.click(await screen.findByRole('button', { name: 'Edit unit' }))
    await userEvent.click(within(await screen.findByRole('dialog', { name: 'Edit pumping unit' })).getByRole('button', { name: 'Delete this unit' }))
    const question = await screen.findByRole('dialog', { name: 'Delete this pumping unit?' })
    expect(within(question).getByText(/Its 3 inspections are deleted with it/)).toBeInTheDocument()
    await userEvent.click(within(question).getByRole('button', { name: 'Delete unit' }))
    await closed()
    expect(sent).toHaveLength(1)
    expect(await screen.findByText('No pumping unit is recorded on this completion.')).toBeInTheDocument()
  })
})
