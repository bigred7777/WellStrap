import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import {
  answerWellTests, entryCompletion, recordEntryChanges, refusal, wellAndGauging, wellAndGaugingViewOnly, wellTest, wellTests,
} from '@/features/gauging/entryTestData'
import { renderWithProviders } from '@/test/render'
import { TestsTab } from './TestsTab'

const at = { route: '/wells/well-1/tests' }
const cells = (row: HTMLElement) => within(row).getAllByRole('cell').map((x) => x.textContent)
const type = async (dialog: HTMLElement, label: string | RegExp, text: string) => {
  const field = within(dialog).getByLabelText(label)
  await userEvent.clear(field)
  if (text) {
    await userEvent.type(field, text)
  }
}

const readOnly = () => wellTests({ canEnter: false, tests: wellTests().tests.map((x) => ({ ...x, canChange: false })) })

describe('TestsTab', () => {
  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['Date'] })
    vi.setSystemTime(new Date('2026-12-08T15:00:00Z'))
  })
  afterEach(() => vi.useRealTimers())

  it('lists tests newest first with where the rates came from', async () => {
    answerWellTests(readOnly())
    renderWithProviders(<TestsTab />, { ...wellAndGaugingViewOnly, ...at })

    const rows = within(await screen.findByRole('region', { name: 'Tests' })).getAllByRole('row')
    expect(within(rows[0]).getAllByRole('columnheader').map((x) => x.textContent)).toEqual([
      'Date', 'Oil (bbl/d)', 'Water (bbl/d)', 'Gas (MCF/d)', 'From', 'Tbg', 'Csg', 'Line', 'Choke', 'Allocation', 'Comments',
    ])
    expect(cells(rows[1])).toEqual([
      'Dec 8, 2026', '18.00', '6.40', '60.00', '4.50 / 1.60 / 40 over 6 h, 25 MCF injected', '310', '880', '62', '24/64', 'Used', '',
    ])
    expect(cells(rows[2])).toEqual(['Nov 12, 2026', '18.40', '6.00', '62.00', 'Rates as typed', '305', '870', '60', '24/64', 'Used', ''])
    expect(cells(rows[3])).toEqual([
      'Oct 14, 2026', '9.10', '2.20', '31.00', 'Rates as typed', '180', '640', '58', '24/64', 'Not used', 'Lift gas was down half the day',
    ])
  })

  it('has the tests as a graph above the table', async () => {
    answerWellTests(readOnly())
    renderWithProviders(<TestsTab />, { ...wellAndGaugingViewOnly, ...at })

    const table = await screen.findByRole('region', { name: 'Tests' })
    const graph = screen.getByRole('region', { name: 'Tests over time' })
    expect(within(graph).getByRole('img', { name: /^Tests over time, Oct 14, 2026 to Dec 8, 2026/ })).toBeInTheDocument()
    expect(graph.compareDocumentPosition(table) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
  })

  it('names the completion when the well has more than one', async () => {
    answerWellTests(
      wellTests({
        completions: [entryCompletion(1, { name: 'Mesa Verde Unit 1 · Lower zone' }), entryCompletion(2, { name: 'Mesa Verde Unit 1 · Upper zone' })],
        tests: [
          wellTest('2026-12-01', { completionId: 'comp-2', completionName: 'Mesa Verde Unit 1 · Upper zone' }),
          wellTest('2026-11-20', { completionName: 'Mesa Verde Unit 1 · Lower zone' }),
        ],
      }),
    )
    renderWithProviders(<TestsTab />, { ...wellAndGauging, ...at })

    const rows = within(await screen.findByRole('region', { name: 'Tests' })).getAllByRole('row')
    expect(within(rows[0]).getAllByRole('columnheader')[1]).toHaveTextContent('Completion')
    expect(cells(rows[1]).slice(0, 2)).toEqual(['Dec 1, 2026', 'Upper zone'])
    expect(cells(rows[2]).slice(0, 2)).toEqual(['Nov 20, 2026', 'Lower zone'])

    // Adding asks which completion.
    await userEvent.click(screen.getByRole('button', { name: 'Add a test' }))
    const dialog = await screen.findByRole('dialog')
    expect(within(within(dialog).getByLabelText('Completion')).getAllByRole('option').map((x) => x.textContent)).toEqual(['Lower zone', 'Upper zone'])
  })

  it('says when there are none', async () => {
    answerWellTests(wellTests({ tests: [] }))
    renderWithProviders(<TestsTab />, { ...wellAndGauging, ...at })
    expect(await screen.findByText('No tests are recorded for this well yet.')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Add a test' })).toBeInTheDocument()
  })

  it('adds a test by rates', async () => {
    answerWellTests()
    const sent = recordEntryChanges('well-tests')
    renderWithProviders(<TestsTab />, { ...wellAndGauging, ...at })

    await userEvent.click(await screen.findByRole('button', { name: 'Add a test' }))
    const dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByLabelText('Date')).toHaveValue('2026-12-08')
    expect(within(dialog).getByLabelText('Date')).toHaveAttribute('max', '2026-12-08')
    expect(within(dialog).getByLabelText(/Use this test for allocation/)).toBeChecked()
    expect(within(dialog).queryByLabelText('Completion')).not.toBeInTheDocument()
    await type(dialog, 'Date', '2026-12-05')
    await type(dialog, 'Oil (bbl/d)', '17.5')
    await type(dialog, 'Water (bbl/d)', '6')
    await type(dialog, 'Gas (MCF/d)', '58')
    await type(dialog, 'Tubing psi', '300')
    await type(dialog, 'Choke', '24/64')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())

    expect(sent).toEqual([
      {
        method: 'POST',
        path: 'comp-1/save',
        body: {
          date: '2026-12-05', testHours: null, oil: 17.5, water: 6, gas: 58, gasInjected: null, useForAllocation: true,
          tubingPressure: 300, casingPressure: null, linePressure: null, choke: '24/64', strokesPerMinute: null, strokeLength: null,
          comments: null,
        },
      },
    ])
  })

  it('adds a test by volumes and shows the rates as they are typed', async () => {
    answerWellTests()
    const sent = recordEntryChanges('well-tests')
    renderWithProviders(<TestsTab />, { ...wellAndGauging, ...at })

    await userEvent.click(await screen.findByRole('button', { name: 'Add a test' }))
    const dialog = await screen.findByRole('dialog')
    await type(dialog, 'Test hours', '6')
    // With hours the three figures are what was measured, and each shows what it makes in a day.
    await type(dialog, 'Oil (bbl)', '4.5')
    await type(dialog, 'Water (bbl)', '1.6')
    await type(dialog, 'Gas (MCF)', '40')
    expect(within(dialog).getByText('18.00 bbl/d')).toBeInTheDocument()
    expect(within(dialog).getByText('6.40 bbl/d')).toBeInTheDocument()
    expect(within(dialog).getByText('160.00 MCF/d')).toBeInTheDocument()
    await type(dialog, 'Gas injected (MCF)', '25')
    expect(within(dialog).getByText('60.00 MCF/d net of gas injected')).toBeInTheDocument()
    await userEvent.click(within(dialog).getByLabelText(/Use this test for allocation/))
    await type(dialog, 'Comments', 'Short test')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(sent).toHaveLength(1))

    expect(sent[0].body).toMatchObject({
      date: '2026-12-08', testHours: 6, oil: 4.5, water: 1.6, gas: 40, gasInjected: 25, useForAllocation: false, comments: 'Short test',
    })
  })

  it('edits a test with what was typed and deletes one', async () => {
    answerWellTests()
    const sent = recordEntryChanges('well-tests')
    renderWithProviders(<TestsTab />, { ...wellAndGauging, ...at })

    await userEvent.click(await screen.findByRole('button', { name: 'Edit test of Dec 8, 2026' }))
    let dialog = await screen.findByRole('dialog')
    // The day is the test's identity: it is shown, not changed.
    expect(within(dialog).getByLabelText('Date')).toBeDisabled()
    expect(within(dialog).getByLabelText('Test hours')).toHaveValue(6)
    expect(within(dialog).getByLabelText('Oil (bbl)')).toHaveValue(4.5)
    expect(within(dialog).getByLabelText('Gas injected (MCF)')).toHaveValue(25)
    // Clearing the hours turns the figures into rates; nothing of the volumes is sent.
    await type(dialog, 'Test hours', '')
    await type(dialog, 'Gas injected (MCF)', '')
    await type(dialog, 'Oil (bbl/d)', '19')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())

    await userEvent.click(screen.getByRole('button', { name: 'Edit test of Nov 12, 2026' }))
    dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByLabelText('Test hours')).toHaveValue(null)
    expect(within(dialog).getByLabelText('Oil (bbl/d)')).toHaveValue(18.4)
    await userEvent.click(within(dialog).getByRole('button', { name: 'Cancel' }))

    await userEvent.click(screen.getByRole('button', { name: 'Delete test of Oct 14, 2026' }))
    await userEvent.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Delete' }))
    await waitFor(() => expect(sent).toHaveLength(2))

    expect(sent[0]).toMatchObject({ method: 'POST', path: 'comp-1/save', body: { date: '2026-12-08', testHours: null, oil: 19, water: 1.6, gas: 40, gasInjected: null } })
    expect(sent[1]).toEqual({ method: 'DELETE', path: 'comp-1?Date=2026-10-14', body: undefined })
  })

  it('shows a refusal beside the field it is about', async () => {
    answerWellTests()
    recordEntryChanges('well-tests', {}, () => refusal('WellStrap:WellTests:InvalidHours', 'Test hours are above 0 and at most 744.'))
    renderWithProviders(<TestsTab />, { ...wellAndGauging, ...at })

    await userEvent.click(await screen.findByRole('button', { name: 'Add a test' }))
    const dialog = await screen.findByRole('dialog')
    await type(dialog, 'Test hours', '0')
    await type(dialog, 'Oil (bbl)', '4')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))

    const alert = await within(dialog).findByRole('alert')
    expect(alert).toHaveTextContent('Test hours are above 0 and at most 744.')
    expect(within(dialog).getByLabelText('Test hours').parentElement).toContainElement(alert)
    expect(within(dialog).getAllByRole('alert')).toHaveLength(1)
  })

  it('leaves a test on a closed day without actions', async () => {
    answerWellTests(wellTests({ tests: [wellTest('2026-12-08'), wellTest('2026-10-14', { canChange: false })] }))
    renderWithProviders(<TestsTab />, { ...wellAndGauging, ...at })

    expect(await screen.findByRole('button', { name: 'Edit test of Dec 8, 2026' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Edit test of Oct 14, 2026' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Delete test of Oct 14, 2026' })).not.toBeInTheDocument()
  })

  it('hides every action when the server says this user cannot enter', async () => {
    answerWellTests(readOnly())
    renderWithProviders(<TestsTab />, { ...wellAndGaugingViewOnly, ...at })
    const table = await screen.findByRole('region', { name: 'Tests' })
    // The graph's choices are not actions on the tests.
    expect(within(table).queryAllByRole('button')).toHaveLength(0)
    expect(screen.queryByRole('columnheader', { name: 'Actions' })).not.toBeInTheDocument()
  })
})
