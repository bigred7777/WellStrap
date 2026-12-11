import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { renderWithProviders } from '@/test/render'
import { canEdit, fieldEntry } from '../testData'
import { PumpingUnitTab } from './PumpingUnitTab'
import { answerUnits, grades, record, unit, view } from './testData'

const at = { route: '/wells/well-1/pumping-unit' }
const closed = () => waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
const chosen = (dialog: HTMLElement) =>
  within(dialog).getAllByRole('radiogroup').slice(1).map((group) => within(group).getAllByRole('radio').find((x) => (x as HTMLInputElement).checked)?.getAttribute('value'))

describe('InspectionDialog', () => {
  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['Date'] })
    vi.setSystemTime(new Date('2026-12-11T15:00:00Z'))
  })
  afterEach(() => vi.useRealTimers())

  it('adds an inspection: twelve parts, all not checked to start, and "Mark the rest Good" leaves what was graded', async () => {
    answerUnits()
    const sent = record('post', 'unit-1/inspection')
    renderWithProviders(<PumpingUnitTab />, { ...fieldEntry, ...at })
    await userEvent.click(await screen.findByRole('button', { name: 'Add an inspection' }))
    const dialog = await screen.findByRole('dialog', { name: 'Add an inspection' })
    expect(within(dialog).getByText(/Halvorsen C-228D-213-86, San Andres/)).toBeInTheDocument()
    expect(within(dialog).getByLabelText('Date')).toHaveValue('2026-12-11')

    const parts = within(dialog).getAllByRole('radiogroup').slice(1)
    expect(parts.map((x) => x.getAttribute('aria-label'))).toEqual([
      'Brake', 'Base and tie-downs', 'Structure and bolts', 'Alignment and level', 'Bridle and polished rod', 'Saddle bearing', 'Tail bearing', 'Wrist pins', 'Gearbox seals',
      'Gearbox oil', 'Belts and sheaves', 'Guards and ladder',
    ])
    expect(within(parts[0]).getAllByRole('radio').map((x) => x.parentElement?.textContent)).toEqual(['Good', 'Fair', 'Poor', 'Not checked'])
    expect(chosen(dialog)).toEqual(Array(12).fill('0'))

    await userEvent.click(within(parts[6]).getByRole('radio', { name: 'Poor' }))
    await userEvent.click(within(parts[0]).getByRole('radio', { name: 'Fair' }))
    await userEvent.click(within(dialog).getByRole('button', { name: 'Mark the rest Good' }))
    expect(chosen(dialog)).toEqual(['2', '1', '1', '1', '1', '1', '3', '1', '1', '1', '1', '1'])
    await userEvent.click(within(parts[11]).getByRole('radio', { name: 'Not checked' }))

    await userEvent.type(within(dialog).getByLabelText('Inspected by'), ' M. Reyes ')
    await userEvent.type(within(dialog).getByLabelText('Strokes per minute'), '7.1')
    await userEvent.type(within(dialog).getByLabelText('Stroke length (in)'), '74')
    await userEvent.click(within(within(dialog).getByRole('radiogroup', { name: 'Running' })).getByRole('radio', { name: 'Auto' }))
    await userEvent.type(within(dialog).getByLabelText('Run time (%)'), '62')
    await userEvent.click(within(dialog).getByLabelText('Gear oil needs changing'))
    await userEvent.type(within(dialog).getByLabelText('Comments'), 'Tail bearing noisy.')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await closed()

    expect(sent).toEqual([{
      date: '2026-12-11', inspectedBy: 'M. Reyes', company: null, strokesPerMinute: 7.1, strokeLength: 74, running: 3, runTimePercent: 62,
      grades: [2, 1, 1, 1, 1, 1, 3, 1, 1, 1, 1, 0], gearOilNeedsChanging: true, comments: 'Tail bearing noisy.',
    }])
  })

  it('edits an inspection as it was, and deletes one only with Edit wells, after asking', async () => {
    answerUnits()
    const saved = record('put', 'insp-1/inspection')
    const deleted = record('delete', 'insp-1/inspection', view({ current: unit({ inspections: [] }) }))
    renderWithProviders(<PumpingUnitTab />, { ...canEdit, ...at })

    await userEvent.click(await screen.findByRole('button', { name: 'Edit the inspection of Feb 2, 2024' }))
    let dialog = await screen.findByRole('dialog', { name: 'Edit inspection' })
    expect(within(dialog).getByLabelText('Date')).toHaveValue('2024-02-02')
    expect(within(dialog).getByLabelText('Inspected by')).toHaveValue('M. Reyes')
    expect(chosen(dialog)).toEqual(grades(1, { 6: 3, 0: 2 }).map(String))
    expect(within(within(dialog).getByRole('radiogroup', { name: 'Running' })).getByRole('radio', { name: 'Hand' })).toBeChecked()
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await closed()
    expect(saved[0]).toMatchObject({ date: '2024-02-02', inspectedBy: 'M. Reyes', company: null, running: 1, runTimePercent: null, grades: grades(1, { 6: 3, 0: 2 }) })

    await userEvent.click(screen.getByRole('button', { name: 'Edit the inspection of Feb 2, 2024' }))
    dialog = await screen.findByRole('dialog', { name: 'Edit inspection' })
    await userEvent.click(within(dialog).getByRole('button', { name: 'Delete this inspection' }))
    await userEvent.click(within(await screen.findByRole('dialog', { name: 'Delete the inspection of Feb 2, 2024?' })).getByRole('button', { name: 'Delete' }))
    await closed()
    expect(deleted).toHaveLength(1)
    expect(await screen.findByText('This unit has not been inspected.')).toBeInTheDocument()
  })

  it('has no delete for someone with field entry only', async () => {
    answerUnits()
    renderWithProviders(<PumpingUnitTab />, { ...fieldEntry, ...at })
    await userEvent.click(await screen.findByRole('button', { name: 'Edit the inspection of Feb 2, 2024' }))
    const dialog = await screen.findByRole('dialog', { name: 'Edit inspection' })
    expect(within(dialog).queryByRole('button', { name: 'Delete this inspection' })).not.toBeInTheDocument()
  })
})
