import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import {
  answerWellInjection, entryCompletion, injectionDay, recordEntryChanges, wellAndGauging, wellAndGaugingViewOnly, wellInjection,
} from '@/features/gauging/entryTestData'
import { renderWithProviders } from '@/test/render'
import { InjectionTab } from './InjectionTab'

const at = { route: '/wells/well-1/injection' }
const cells = (row: HTMLElement) => within(row).getAllByRole('cell').map((x) => x.textContent)
const type = async (dialog: HTMLElement, label: string | RegExp, text: string) => {
  const field = within(dialog).getByLabelText(label)
  await userEvent.clear(field)
  if (text) {
    await userEvent.type(field, text)
  }
}

const readOnly = () => wellInjection({ canEnter: false, days: wellInjection().days.map((x) => ({ ...x, canChange: false })) })

describe('InjectionTab', () => {
  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['Date'] })
    vi.setSystemTime(new Date('2026-12-08T15:00:00Z'))
  })
  afterEach(() => vi.useRealTimers())

  it('shows days newest first with estimates marked and negatives red', async () => {
    answerWellInjection(readOnly())
    renderWithProviders(<InjectionTab />, { ...wellAndGaugingViewOnly, ...at })

    const rows = await screen.findAllByRole('row')
    expect(within(rows[0]).getAllByRole('columnheader').map((x) => x.textContent)).toEqual([
      'Date', 'Product', 'Reading', 'Adj.', 'Volume', 'Tbg', 'Csg', 'Comments',
    ])
    expect(cells(rows[1])).toEqual(['Dec 7, 2026', 'Water', '96,410', '', '289.00 bblest.', '1,235', '15', ''])
    expect(cells(rows[2])).toEqual(['Dec 7, 2026', 'CO2', '20,118', '', '410 MCF', '1,410', '15', ''])
    expect(cells(rows[3])).toEqual(['Dec 6, 2026', 'Water', 'not read', '', '289.00 bblest.', '', '', ''])
    expect(cells(rows[4])).toEqual(['Dec 5, 2026', 'Water', '95,832', '', '-301.50 bbl', '1,230', '10', 'Meter replaced.'])
    expect(within(rows[4]).getByText('-301.50 bbl')).toHaveClass('text-red-700')
    expect(within(rows[2]).getByText('410 MCF')).not.toHaveClass('text-red-700')
    expect(screen.queryAllByRole('button')).toHaveLength(0)
  })

  it('says when there are none', async () => {
    answerWellInjection(wellInjection({ days: [] }))
    renderWithProviders(<InjectionTab />, { ...wellAndGauging, ...at })
    expect(await screen.findByText('No injection readings are recorded for this well yet.')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Add a reading' })).toBeInTheDocument()
  })

  it('adds a reading, choosing the product and showing the volume since the last reading', async () => {
    answerWellInjection()
    const sent = recordEntryChanges('injection')
    renderWithProviders(<InjectionTab />, { ...wellAndGauging, ...at })

    await userEvent.click(await screen.findByRole('button', { name: 'Add a reading' }))
    const dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByLabelText('Date')).toHaveValue('2026-12-08')
    expect(within(dialog).getByLabelText('Date')).toHaveAttribute('max', '2026-12-08')
    expect(within(dialog).getByLabelText('Product')).toHaveValue('1')
    expect(within(within(dialog).getByLabelText('Product')).getAllByRole('option').map((x) => x.textContent)).toEqual(['Water', 'Gas', 'CO2', 'Other'])
    expect(within(dialog).queryByLabelText('Completion')).not.toBeInTheDocument()

    await type(dialog, 'Meter reading', '96702')
    expect(within(dialog).getByText('292.00 bbl since Dec 7')).toBeInTheDocument()
    // The CO2 meter is another meter with its own last reading.
    await userEvent.selectOptions(within(dialog).getByLabelText('Product'), 'CO2')
    await type(dialog, 'Meter reading', '20530')
    expect(within(dialog).getByText('412 MCF since Dec 7')).toBeInTheDocument()
    // An adjustment counts toward what went in.
    await type(dialog, 'Adjustment', '8')
    expect(within(dialog).getByText('420 MCF since Dec 7')).toBeInTheDocument()
    // A meter never read before has nothing to measure from.
    await userEvent.selectOptions(within(dialog).getByLabelText('Product'), 'Gas')
    expect(within(dialog).getByText('The first reading of this meter. Volumes are counted from the next one.')).toBeInTheDocument()
    await userEvent.selectOptions(within(dialog).getByLabelText('Product'), 'CO2')
    await type(dialog, 'Tubing psi', '1415')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())

    expect(sent).toEqual([
      {
        method: 'POST',
        path: 'comp-1/save',
        body: { product: 3, date: '2026-12-08', reading: 20530, adjustment: 8, tubingPressure: 1415, casingPressure: null, comments: null },
      },
    ])
  })

  it('asks which completion when the well has more than one, offering the injectors first', async () => {
    answerWellInjection(
      wellInjection({
        completions: [
          entryCompletion(1, { name: 'Mesa Verde Unit 1 · Lower zone', isOffered: false }),
          entryCompletion(2, { name: 'Mesa Verde Unit 1 · Upper zone' }),
        ],
        days: [injectionDay('2026-12-07', { completionId: 'comp-2', completionName: 'Mesa Verde Unit 1 · Upper zone' })],
      }),
    )
    const sent = recordEntryChanges('injection')
    renderWithProviders(<InjectionTab />, { ...wellAndGauging, ...at })

    const rows = await screen.findAllByRole('row')
    expect(within(rows[0]).getAllByRole('columnheader')[1]).toHaveTextContent('Completion')
    expect(cells(rows[1])[1]).toBe('Upper zone')
    await userEvent.click(screen.getByRole('button', { name: 'Add a reading' }))
    const dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByLabelText('Completion')).toHaveValue('comp-2')
    await type(dialog, 'Meter reading', '96500')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(sent).toHaveLength(1))
    expect(sent[0].path).toBe('comp-2/save')
  })

  it('edits a reading and deletes one', async () => {
    answerWellInjection()
    const sent = recordEntryChanges('injection')
    renderWithProviders(<InjectionTab />, { ...wellAndGauging, ...at })

    await userEvent.click(await screen.findByRole('button', { name: 'Edit CO2 reading of Dec 7, 2026' }))
    const dialog = await screen.findByRole('dialog')
    // The day and the product are the reading's identity: shown, not changed.
    expect(within(dialog).getByLabelText('Date')).toBeDisabled()
    expect(within(dialog).getByLabelText('Product')).toBeDisabled()
    expect(within(dialog).getByLabelText('Meter reading')).toHaveValue(20118)
    await type(dialog, 'Meter reading', '20120')
    await type(dialog, 'Comments', 'Read again')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())

    await userEvent.click(screen.getByRole('button', { name: 'Delete Water reading of Dec 5, 2026' }))
    await userEvent.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Delete' }))
    await waitFor(() => expect(sent).toHaveLength(2))

    expect(sent[0]).toEqual({
      method: 'POST',
      path: 'comp-1/save',
      body: { product: 3, date: '2026-12-07', reading: 20120, adjustment: 0, tubingPressure: 1410, casingPressure: 15, comments: 'Read again' },
    })
    expect(sent[1]).toEqual({ method: 'DELETE', path: 'comp-1?Product=1&Date=2026-12-05', body: undefined })
  })

  it('has no actions on a day that was not read or that is closed', async () => {
    answerWellInjection(
      wellInjection({ days: [...wellInjection().days.slice(0, 3), injectionDay('2026-12-05', { canChange: false })] }),
    )
    renderWithProviders(<InjectionTab />, { ...wellAndGauging, ...at })

    expect(await screen.findByRole('button', { name: 'Edit Water reading of Dec 7, 2026' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /reading of Dec 6, 2026/ })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /reading of Dec 5, 2026/ })).not.toBeInTheDocument()
  })
})
