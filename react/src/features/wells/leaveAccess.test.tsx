import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { useDeleteAssignment, useDeleteCompletion, useDeleteWellbore, useRecordChange, useUpdateWell } from './api'
import { LeaveAccessDialog } from './LeaveAccessDialog'
import { canEdit, overview } from './testData'

const leaves = () =>
  HttpResponse.json(
    { error: { code: 'WellStrap:Access:WouldLeaveYourAccess', message: 'After this change the well will no longer be in your access.' } },
    { status: 403 },
  )

/** Every change that can take a well out of someone's access, each behind a button. */
function Harness() {
  const record = useRecordChange('well-1', 'comp-1')
  const update = useUpdateWell('well-1')
  const entry = useDeleteAssignment('well-1', 'comp-1')
  const completion = useDeleteCompletion('well-1')
  const wellbore = useDeleteWellbore('well-1')
  return (
    <>
      <button onClick={() => record.mutate({ effectiveDate: '2026-12-01', statusId: 'st-a', routeId: 'route-9' } as never)}>record</button>
      <button onClick={() => update.mutate({ leaseId: 'lease-2', wellNumber: '14H' } as never)}>update</button>
      <button onClick={() => entry.mutate('as-2')}>entry</button>
      <button onClick={() => completion.mutate('comp-1')}>completion</button>
      <button onClick={() => wellbore.mutate('wb-1')}>wellbore</button>
      {[record, update, entry, completion, wellbore].map((mutation, index) => (
        <LeaveAccessDialog key={index} mutation={mutation} wellName="Arroyo State # 14H" />
      ))}
      <output>{record.error || update.error ? 'failed' : 'ok'}</output>
    </>
  )
}

/** Refuses each request until it carries the confirmation, and records what was asked. */
function setUp() {
  const asked: string[] = []
  const answer = async ({ request }: { request: Request }) => {
    const url = new URL(request.url)
    const body = request.method === 'DELETE' ? null : ((await request.json()) as { confirmLeavesAccess?: boolean })
    const confirmed = body ? body.confirmLeavesAccess === true : url.searchParams.get('confirmLeavesAccess') === 'true'
    asked.push(`${request.method} ${url.pathname}${url.search}${body ? ` confirm=${body.confirmLeavesAccess ?? false}` : ''}`)
    return confirmed ? HttpResponse.json(overview()) : leaves()
  }
  server.use(
    http.post('*/api/app/wells/well-1/record-change/comp-1', answer),
    http.put('*/api/app/wells/well-1', answer),
    http.delete('*/api/app/wells/well-1/assignment', answer),
    http.delete('*/api/app/wells/well-1/completion/comp-1', answer),
    http.delete('*/api/app/wells/well-1/wellbore/wb-1', answer),
    http.get('*/api/app/wells', () => HttpResponse.json({ totalCount: 0, items: [] })),
  )
  return asked
}

describe('a change that takes a well out of your access', () => {
  it('is asked about first, and going back leaves it unsaved', async () => {
    const asked = setUp()
    renderWithProviders(<Harness />, { ...canEdit, route: '/wells/well-1' })

    await userEvent.click(await screen.findByRole('button', { name: 'record' }))
    const dialog = await screen.findByRole('dialog', { name: 'The well will leave your access' })
    expect(dialog).toHaveTextContent('After this change Arroyo State # 14H will no longer be in your access. You will no longer see it. Save anyway?')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Go back' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(asked).toEqual(['POST /api/app/wells/well-1/record-change/comp-1 confirm=false'])
  })

  it.each([
    ['record', 'POST /api/app/wells/well-1/record-change/comp-1 confirm=true'],
    ['update', 'PUT /api/app/wells/well-1 confirm=true'],
    ['entry', 'DELETE /api/app/wells/well-1/assignment?completionId=comp-1&assignmentId=as-2&confirmLeavesAccess=true'],
    ['completion', 'DELETE /api/app/wells/well-1/completion/comp-1?confirmLeavesAccess=true'],
    ['wellbore', 'DELETE /api/app/wells/well-1/wellbore/wb-1?confirmLeavesAccess=true'],
  ])('"Save and leave" sends the %s again with the confirmation and goes to the wells list', async (button, second) => {
    const asked = setUp()
    const { router } = renderWithProviders(<Harness />, { ...canEdit, route: '/wells/well-1' })

    await userEvent.click(await screen.findByRole('button', { name: button }))
    await userEvent.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Save and leave' }))
    await waitFor(() => expect(router.state.location.pathname).toBe('/wells'))
    expect(asked).toHaveLength(2)
    expect(asked[1]).toBe(second)
    expect(asked[0]).not.toContain('confirm=true')
    expect(asked[0]).not.toContain('confirmLeavesAccess=true')
  })

  it('leaves any other refusal to the form that sent it', async () => {
    server.use(http.put('*/api/app/wells/well-1', () => HttpResponse.json({ error: { code: 'WellStrap:Wells:DuplicateNumber', message: 'Taken.' } }, { status: 403 })))
    renderWithProviders(<Harness />, { ...canEdit, route: '/wells/well-1' })
    await userEvent.click(await screen.findByRole('button', { name: 'update' }))
    expect(await screen.findByText('failed')).toBeInTheDocument()
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  })
})
