import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { terms } from '@/lib/terms'
import { answerFormData, canAll, canEdit, completion, entry, overview, viewOnly, wellbore } from './testData'
import { WellOverviewPage } from './WellOverviewPage'

function wellReturns(well: object) {
  server.use(http.get('*/api/app/wells/well-1', () => HttpResponse.json(well)))
}

const at = { route: '/wells/well-1' }

describe('WellOverviewPage', () => {
  it('heads the page with lease, well number, API number and current status', async () => {
    wellReturns(overview())
    renderWithProviders(<WellOverviewPage />, { ...viewOnly, ...at })

    expect(await screen.findByRole('heading', { level: 1, name: 'Arroyo State # 14H' })).toBeInTheDocument()
    const header = screen.getByRole('heading', { level: 1 }).parentElement!
    expect(within(header).getByText('Shut-in')).toBeInTheDocument()
    expect(within(header).getByText('API 30-015-91234')).toBeInTheDocument()
    expect(screen.getByText('Juniper Basin Oil')).toBeInTheDocument()
  })

  it('shows each wellbore with its completions, and history newest first', async () => {
    wellReturns(
      overview({
        wellbores: [
          wellbore(1, [completion(1, [entry('as-2', '2025-06-01'), entry('as-1', '2024-01-01')], { name: 'Vertical' })], { name: 'Original hole' }),
          wellbore(2, [completion(1, [entry('as-3', '2021-09-01')], { id: 'comp-2', name: 'Lateral' })], { name: 'Sidetrack 1', isHorizontal: true }),
        ],
      }),
    )
    renderWithProviders(<WellOverviewPage />, { ...viewOnly, ...at })

    expect(await screen.findByRole('region', { name: 'Wellbore 1 · Original hole' })).toBeInTheDocument()
    expect(within(screen.getByRole('region', { name: 'Wellbore 2 · Sidetrack 1' })).getByText('Horizontal')).toBeInTheDocument()

    const first = screen.getByRole('region', { name: 'Completion 1 · Vertical · wellbore 1' })
    const dates = within(first).getAllByRole('row').slice(1).map((x) => within(x).getAllByRole('cell')[0].textContent)
    expect(dates).toEqual(['Jun 1, 2025', 'Jan 1, 2024'])
    expect(screen.getByRole('region', { name: 'Completion 1 · Lateral · wellbore 2' })).toBeInTheDocument()
  })

  it('uses the word from terms.completion in headings and buttons', async () => {
    wellReturns(overview())
    renderWithProviders(<WellOverviewPage />, { ...canEdit, ...at })

    expect(await screen.findByRole('heading', { level: 2, name: terms.completions })).toBeInTheDocument()
    expect(screen.getByRole('region', { name: `${terms.completion} 1` })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: `Add a ${terms.completion.toLowerCase()}` })).toBeInTheDocument()
  })

  it('shows an inactive foreman on the record, marked "(inactive)"', async () => {
    wellReturns(
      overview({
        wellbores: [
          wellbore(1, [completion(1, [entry('as-1', '2024-01-01', { foreman: { id: 'item-4-3', name: 'Gone Foreman', isActive: false } })])]),
        ],
      }),
    )
    renderWithProviders(<WellOverviewPage />, { ...viewOnly, ...at })

    expect((await screen.findAllByText('Gone Foreman (inactive)')).length).toBeGreaterThan(0)
  })

  it('hides the edit and delete actions without their permissions', async () => {
    wellReturns(overview())
    const view = renderWithProviders(<WellOverviewPage />, { ...viewOnly, ...at })
    await screen.findByRole('heading', { level: 1 })
    for (const name of ['Edit identification', 'Record a change', 'Add a wellbore', 'Delete well', 'Edit']) {
      expect(screen.queryByRole('button', { name })).not.toBeInTheDocument()
    }
    expect(screen.queryByRole('button', { name: /Correct the entry/ })).not.toBeInTheDocument()
    view.unmount()

    wellReturns(overview())
    const edit = renderWithProviders(<WellOverviewPage />, { ...canEdit, ...at })
    expect(await screen.findByRole('button', { name: 'Record a change' })).toBeInTheDocument()
    expect(screen.getAllByRole('button', { name: /Correct the entry/ })).toHaveLength(2)
    expect(screen.queryByRole('button', { name: 'Delete well' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Delete the entry/ })).not.toBeInTheDocument()
    edit.unmount()

    wellReturns(overview())
    renderWithProviders(<WellOverviewPage />, { ...canAll, ...at })
    expect(await screen.findByRole('button', { name: 'Delete well' })).toBeInTheDocument()
    expect(screen.getAllByRole('button', { name: /Delete the entry/ })).toHaveLength(2)
  })

  it("asks for the well's name to be typed before deleting it", async () => {
    wellReturns(overview())
    let deleted = 0
    server.use(
      http.delete('*/api/app/wells/well-1', () => {
        deleted++
        return new HttpResponse(null, { status: 204 })
      }),
    )
    const { router } = renderWithProviders(<WellOverviewPage />, { ...canAll, ...at })

    await userEvent.click(await screen.findByRole('button', { name: 'Delete well' }))
    const dialog = await screen.findByRole('dialog')
    const confirm = within(dialog).getByRole('button', { name: 'Delete well' })
    expect(confirm).toBeDisabled()

    await userEvent.type(within(dialog).getByLabelText(/Type the well.s name/), 'Arroyo State # 14')
    expect(confirm).toBeDisabled()
    await userEvent.type(within(dialog).getByLabelText(/Type the well.s name/), 'h')
    expect(confirm).toBeEnabled()
    await userEvent.click(confirm)

    await waitFor(() => expect(router.state.location.pathname).toBe('/wells'))
    expect(deleted).toBe(1)
  })

  it('shows "Well not found" for an unknown id', async () => {
    server.use(
      http.get('*/api/app/wells/well-1', () =>
        HttpResponse.json({ error: { message: 'There is no entity Well with id = well-1.' } }, { status: 404 }),
      ),
    )
    renderWithProviders(<WellOverviewPage />, { ...viewOnly, ...at })

    expect(await screen.findByRole('heading', { name: 'Well not found' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Back to wells' })).toHaveAttribute('href', '/wells')
  })

  it('adds a sidetrack through the wellbore dialog and shows it', async () => {
    wellReturns(overview())
    answerFormData()
    const posted: unknown[] = []
    server.use(
      http.post('*/api/app/wells/well-1/wellbore', async ({ request }) => {
        posted.push(await request.json())
        return HttpResponse.json(
          overview({ wellbores: [...(overview().wellbores as object[]), wellbore(2, [], { name: 'Sidetrack 1', isHorizontal: true })] }),
        )
      }),
    )
    renderWithProviders(<WellOverviewPage />, { ...canEdit, ...at })

    await userEvent.click(await screen.findByRole('button', { name: 'Add a wellbore' }))
    const dialog = await screen.findByRole('dialog')
    await userEvent.type(within(dialog).getByLabelText('Wellbore name'), 'Sidetrack 1')
    await userEvent.click(within(dialog).getByLabelText('Horizontal'))
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('region', { name: 'Wellbore 2 · Sidetrack 1' })).toBeInTheDocument()
    expect(posted[0]).toMatchObject({ name: 'Sidetrack 1', isHorizontal: true, totalDepth: null })
  })
})
