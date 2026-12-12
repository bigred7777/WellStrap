import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { renderWithProviders } from '@/test/render'
import { canAll, canEdit, fieldEntry, viewOnly } from '../testData'
import { todayIso } from '../format'
import { FluidLevelsTab } from './FluidLevelsTab'
import { answerWellDetail, recordChanges, wellDetailWith } from './testData'

const at = { route: '/wells/well-1/fluid-levels' }
const cells = (row: HTMLElement) => within(row).getAllByRole('cell').map((x) => x.textContent)

describe('FluidLevelsTab', () => {
  it('says nothing is recorded yet and offers the first action', async () => {
    answerWellDetail(wellDetailWith((x) => (x.wellbores[0].completions[0].fluidLevels = [])))
    renderWithProviders(<FluidLevelsTab />, { ...canEdit, ...at })

    expect(await screen.findByText('No fluid levels are recorded for this well yet.')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Add a fluid level' })).toBeInTheDocument()
  })

  it('lists its records with depths in feet', async () => {
    answerWellDetail()
    renderWithProviders(<FluidLevelsTab />, { ...viewOnly, ...at })

    const rows = within(await screen.findByRole('region', { name: 'Completion 1 · San Andres' })).getAllByRole('row')
    expect(within(rows[0]).getAllByRole('columnheader').map((x) => x.textContent)).toEqual([
      'Date', 'Depth to fluid (ft)', 'Kind', 'Stable', 'Comments',
    ])
    expect(cells(rows[1])).toEqual(['Oct 1, 2026', '6,200', 'Producing', 'Yes', ''])
    expect(cells(rows[2])).toEqual(['Sep 15, 2025', '6,050', 'Static', 'No', 'After a 48 hour shut-in.'])
  })

  it('has the levels as a graph above the records', async () => {
    // The graph reaches back three years from today.
    vi.useFakeTimers({ toFake: ['Date'] })
    vi.setSystemTime(new Date('2026-12-08T15:00:00Z'))
    answerWellDetail()
    renderWithProviders(<FluidLevelsTab />, { ...viewOnly, ...at })

    const records = await screen.findByRole('region', { name: 'Completion 1 · San Andres' })
    const graph = screen.getByRole('region', { name: 'Fluid level over time' })
    expect(within(graph).getByRole('img', { name: /^Fluid level over time, Sep 15, 2025 to Oct 1, 2026/ })).toBeInTheDocument()
    expect(graph.compareDocumentPosition(records) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
    vi.useRealTimers()
  })

  it('lists levels newest first per completion', async () => {
    answerWellDetail(
      wellDetailWith((x) => {
        const first = x.wellbores[0].completions[0]
        // Out of order on purpose: the page sorts them, whatever order they arrive in.
        first.fluidLevels = [
          { ...first.fluidLevels[1], id: 'fl-a', date: '2023-01-10' },
          { ...first.fluidLevels[0], id: 'fl-b', date: '2026-10-01' },
          { ...first.fluidLevels[0], id: 'fl-c', date: '2024-07-04' },
        ]
        x.wellbores[0].completions.push({
          ...first,
          id: 'comp-2',
          number: 2,
          name: null,
          strings: [],
          perforations: [],
          fluidLevels: [{ ...first.fluidLevels[0], id: 'fl-d', completionId: 'comp-2', date: '2020-02-02' }],
        })
      }),
    )
    renderWithProviders(<FluidLevelsTab />, { ...viewOnly, ...at })

    const first = await screen.findByRole('region', { name: 'Completion 1 · San Andres' })
    expect(within(first).getAllByRole('row').slice(1).map((x) => cells(x)[0])).toEqual(['Oct 1, 2026', 'Jul 4, 2024', 'Jan 10, 2023'])
    const second = screen.getByRole('region', { name: 'Completion 2' })
    expect(within(second).getAllByRole('row').slice(1).map((x) => cells(x)[0])).toEqual(['Feb 2, 2020'])
  })

  it('adds, edits and deletes through its dialog', async () => {
    answerWellDetail()
    const sent = recordChanges()
    renderWithProviders(<FluidLevelsTab />, { ...canAll, ...at })

    await userEvent.click(await screen.findByRole('button', { name: 'Add a fluid level' }))
    let dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByLabelText('Date')).toHaveValue(todayIso())
    expect(within(dialog).getByLabelText('Date')).toHaveAttribute('max', todayIso())
    await userEvent.type(within(dialog).getByLabelText('Depth to fluid (ft)'), '6325.5')
    await userEvent.selectOptions(within(dialog).getByLabelText('Kind'), 'Static (well shut in)')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())

    await userEvent.click(screen.getByRole('button', { name: 'Edit fluid level of Sep 15, 2025' }))
    dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByLabelText('Kind')).toHaveValue('2')
    expect(within(dialog).getByLabelText(/stable/)).not.toBeChecked()
    await userEvent.click(within(dialog).getByLabelText(/stable/))
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())

    await userEvent.click(screen.getByRole('button', { name: 'Delete fluid level of Oct 1, 2026' }))
    await userEvent.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Delete' }))
    await waitFor(() => expect(sent).toHaveLength(3))

    expect(sent).toEqual([
      { method: 'POST', path: 'fluid-level', body: { completionId: 'comp-1', date: todayIso(), depth: 6325.5, kind: 2, isStable: true, comments: null } },
      {
        method: 'PUT',
        path: 'fluid-level/fl-2',
        body: { completionId: 'comp-1', date: '2025-09-15', depth: 6050, kind: 2, isStable: true, comments: 'After a 48 hour shut-in.' },
      },
      { method: 'DELETE', path: 'fluid-level/fl-1', body: undefined },
    ])
  })

  it('hides actions without the edit permission', async () => {
    answerWellDetail()
    renderWithProviders(<FluidLevelsTab />, { ...viewOnly, ...at })
    const records = await screen.findByRole('region', { name: 'Completion 1 · San Andres' })
    // The graph's choices are not actions on the records.
    expect(within(records).queryAllByRole('button')).toHaveLength(0)
    expect(screen.queryByRole('columnheader', { name: 'Actions' })).not.toBeInTheDocument()
  })

  it('gives someone who enters field readings every action, without the edit permission', async () => {
    answerWellDetail()
    const view = renderWithProviders(<FluidLevelsTab />, { ...fieldEntry, ...at })
    expect((await screen.findAllByRole('button', { name: 'Add a fluid level' })).length).toBeGreaterThan(0)
    expect(screen.getAllByRole('button', { name: /^Edit/ }).length).toBeGreaterThan(0)
    expect(screen.getAllByRole('button', { name: /^Delete/ }).length).toBeGreaterThan(0)
    view.unmount()

    // Editing wells without deleting them is as it was: no Delete.
    answerWellDetail()
    renderWithProviders(<FluidLevelsTab />, { ...canEdit, ...at })
    expect((await screen.findAllByRole('button', { name: /^Edit/ })).length).toBeGreaterThan(0)
    expect(screen.queryByRole('button', { name: /^Delete/ })).not.toBeInTheDocument()
  })
})
