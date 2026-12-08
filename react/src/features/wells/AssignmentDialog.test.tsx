import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it, vi } from 'vitest'
import { refusal } from '@/features/setup/testData'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import type { Assignment, Completion } from './api'
import { AssignmentDialog } from './AssignmentDialog'
import { todayIso } from './format'
import { answerFormData, canEdit, completion, entry, overview } from './testData'

const history = [
  entry('as-2', '2025-06-01', { status: { id: 'st-si', name: 'Shut-in', isActive: true, code: 'SI' }, comments: 'Waiting on workover.' }),
  entry('as-1', '2024-01-01'),
] as unknown as Assignment[]
const subject = completion(1, history) as unknown as Completion

async function ready() {
  const dialog = await screen.findByRole('dialog')
  await within(dialog).findByRole('option', { name: 'Shut-in' })
  await within(dialog).findByRole('option', { name: 'Dana Ortiz' })
  await within(dialog).findByRole('option', { name: 'Route A' })
  await within(dialog).findByRole('option', { name: 'Battery 1' })
  await within(dialog).findByRole('option', { name: 'Rod pump' })
  await within(dialog).findByRole('option', { name: 'Oil' })
  return dialog
}

describe('AssignmentDialog', () => {
  it("record mode starts from the current values with today's date", async () => {
    answerFormData()
    const posted: unknown[] = []
    server.use(
      http.post('*/api/app/wells/well-1/record-change/comp-1', async ({ request }) => {
        posted.push(await request.json())
        return HttpResponse.json(overview())
      }),
    )
    const onClose = vi.fn()
    renderWithProviders(<AssignmentDialog wellId="well-1" completion={subject} mode="record" onClose={onClose} />, canEdit)

    const dialog = await ready()
    expect(within(dialog).getByRole('heading', { name: 'Record a change' })).toBeInTheDocument()
    expect(within(dialog).getByLabelText('Effective date')).toHaveValue(todayIso())
    expect(within(dialog).getByLabelText('Status')).toHaveValue('st-si')
    expect(within(dialog).getByLabelText('Foreman')).toHaveValue('item-4-1')
    // The comment belongs to the earlier entry, not to the new one.
    expect(within(dialog).getByLabelText('Comments')).toHaveValue('')

    await userEvent.selectOptions(within(dialog).getByLabelText('Status'), 'st-a')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Record change' }))

    await vi.waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(posted[0]).toMatchObject({
      effectiveDate: todayIso(), statusId: 'st-a', classId: 'cl-oil', liftTypeId: 'lt-rod', batteryId: 'bat-1',
      foremanId: 'item-4-1', routeId: 'item-6-1', engineerId: null, comments: null,
    })
  })

  it('correct mode starts from the chosen entry and keeps its date', async () => {
    answerFormData()
    const requests: { url: string; body: unknown }[] = []
    server.use(
      http.post('*/api/app/wells/well-1/correct-assignment', async ({ request }) => {
        requests.push({ url: request.url, body: await request.json() })
        return HttpResponse.json(overview())
      }),
    )
    const onClose = vi.fn()
    renderWithProviders(
      <AssignmentDialog wellId="well-1" completion={subject} mode="correct" entry={history[1]} onClose={onClose} />,
      canEdit,
    )

    const dialog = await ready()
    expect(within(dialog).getByRole('heading', { name: 'Correct this entry' })).toBeInTheDocument()
    expect(within(dialog).getByLabelText('Effective date')).toHaveValue('2024-01-01')
    expect(within(dialog).getByLabelText('Status')).toHaveValue('st-a')

    await userEvent.selectOptions(within(dialog).getByLabelText('Route'), 'item-6-2')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save correction' }))

    await vi.waitFor(() => expect(onClose).toHaveBeenCalled())
    const url = new URL(requests[0].url)
    expect(url.searchParams.get('completionId')).toBe('comp-1')
    expect(url.searchParams.get('assignmentId')).toBe('as-1')
    expect(requests[0].body).toMatchObject({ effectiveDate: '2024-01-01', statusId: 'st-a', routeId: 'item-6-2' })
  })

  it('shows the duplicate-date message from the server beside the date', async () => {
    answerFormData()
    server.use(
      http.post('*/api/app/wells/well-1/record-change/comp-1', () =>
        refusal('WellStrap:Completions:DuplicateEffectiveDate', 'There is already an entry effective on that date. Correct that entry instead.'),
      ),
    )
    const onClose = vi.fn()
    renderWithProviders(<AssignmentDialog wellId="well-1" completion={subject} mode="record" onClose={onClose} />, canEdit)

    const dialog = await ready()
    await userEvent.click(within(dialog).getByRole('button', { name: 'Record change' }))

    const alert = await within(dialog).findByRole('alert')
    expect(alert).toHaveTextContent('There is already an entry effective on that date.')
    expect(within(dialog).getByLabelText('Effective date').parentElement).toContainElement(alert)
    expect(within(dialog).getAllByRole('alert')).toHaveLength(1)
    expect(onClose).not.toHaveBeenCalled()
  })

  it('keeps an inactive entry selectable when correcting the entry that already uses it', async () => {
    answerFormData()
    const withGone = [
      entry('as-1', '2024-01-01', { foreman: { id: 'item-4-3', name: 'Gone Foreman', isActive: false } }),
    ] as unknown as Assignment[]
    renderWithProviders(
      <AssignmentDialog
        wellId="well-1"
        completion={completion(1, withGone) as unknown as Completion}
        mode="correct"
        entry={withGone[0]}
        onClose={() => {}}
      />,
      canEdit,
    )

    const dialog = await ready()
    expect(await within(dialog).findByRole('option', { name: 'Gone Foreman (inactive)' })).toBeInTheDocument()
    expect(within(dialog).getByLabelText('Foreman')).toHaveValue('item-4-3')
    // Other inactive entries are still not offered.
    expect(within(dialog).queryByRole('option', { name: /Retired status/ })).not.toBeInTheDocument()
  })
})
