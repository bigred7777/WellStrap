import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { refusal } from '@/features/setup/testData'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { canAll, viewOnly } from '../testData'
import { TargetsCard } from './TargetsCard'

const target = (id: string, from: string, to: string | null, oil: number | null, water: number | null, gas: number | null, comment: string | null = null, completionId = 'comp-1') => ({
  id, completionId, completionName: completionId === 'comp-1' ? 'Mesa Verde Unit # 5' : 'Mesa Verde Unit # 5 · 2 Lateral', from, to, oil, water, gas, comment,
})
const targets = [target('t-2', '2026-09-01', null, 5.5, 17, 11, 'After the pump change'), target('t-1', '2026-01-01', '2026-06-30', 4.8, 15, null, '2026 budget')]
const one = [{ completionId: 'comp-1', name: 'Mesa Verde Unit # 5' }]

function answer(items = targets, refuse?: () => Response) {
  const sent: { method: string; path: string; body: unknown }[] = []
  const record = async ({ request }: { request: Request }) => {
    const text = await request.text()
    sent.push({ method: request.method, path: new URL(request.url).pathname.replace('/api/app/targets/', ''), body: text ? JSON.parse(text) : undefined })
    return refuse?.() ?? HttpResponse.json(items[0] ?? {})
  }
  server.use(
    http.get('*/api/app/targets/well-1/for-well', () => HttpResponse.json({ items })),
    http.post('*/api/app/targets/*', record),
    http.put('*/api/app/targets/*', record),
    http.delete('*/api/app/targets/*', record),
  )
  return sent
}

const card = async () => {
  const region = await screen.findByRole('region', { name: 'Targets' })
  await waitFor(() => expect(within(region).queryByRole('status')).not.toBeInTheDocument())
  return region
}
const closed = () => waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())

describe('TargetsCard', () => {
  it('lists the targets newest first, and one with no end runs until changed', async () => {
    answer()
    renderWithProviders(<TargetsCard wellId="well-1" wellName="Mesa Verde Unit # 5" completions={one} />, viewOnly)

    const region = await card()
    expect(within(region).getAllByRole('columnheader').map((x) => x.textContent)).toEqual(['From', 'To', 'Oil (bbl)', 'Water (bbl)', 'Gas (MCF)', 'Comment'])
    const rows = within(region).getAllByRole('row').slice(1).map((x) => within(x).getAllByRole('cell').map((c) => c.textContent))
    expect(rows).toEqual([
      ['Sep 1, 2026', 'until changed', '5.50', '17.00', '11.00', 'After the pump change'],
      ['Jan 1, 2026', 'Jun 30, 2026', '4.80', '15.00', '', '2026 budget'],
    ])
    expect(within(region).queryAllByRole('button')).toEqual([])
  })

  it('says when there are none', async () => {
    answer([])
    renderWithProviders(<TargetsCard wellId="well-1" wellName="Mesa Verde Unit # 5" completions={one} />, canAll)
    expect(within(await card()).getByText(/No targets have been entered/)).toBeInTheDocument()
  })

  it('adds a target, saying which earlier one it will end', async () => {
    const sent = answer()
    renderWithProviders(<TargetsCard wellId="well-1" wellName="Mesa Verde Unit # 5" completions={one} />, canAll)

    await userEvent.click(within(await card()).getByRole('button', { name: 'Add a target' }))
    const dialog = await screen.findByRole('dialog', { name: 'Add a target · Mesa Verde Unit # 5' })
    expect(within(dialog).queryByLabelText('Completion')).not.toBeInTheDocument()
    await userEvent.type(within(dialog).getByLabelText('From'), '2027-01-01')
    expect(within(dialog).getByText('The target that started Sep 1, 2026 will end on Dec 31, 2026.')).toBeInTheDocument()
    await userEvent.type(within(dialog).getByLabelText('Oil (bbl/day)'), '5.2')
    await userEvent.type(within(dialog).getByLabelText('Gas (MCF/day)'), '10.5')
    await userEvent.type(within(dialog).getByLabelText('Comment'), ' 2027 budget ')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(sent).toHaveLength(1))
    await closed()
    expect(sent[0]).toEqual({ method: 'POST', path: 'comp-1/to-completion', body: { from: '2027-01-01', to: null, oil: 5.2, water: null, gas: 10.5, comment: '2027 budget' } })
  })

  it('says nothing about ending a target the new one does not reach, and shows an overlap refusal in words', async () => {
    const sent = answer(targets, () => refusal('WellStrap:Targets:Overlaps', 'This would overlap the target from Sep 1, 2026 to until changed. Change that one first, or end this one before it.'))
    renderWithProviders(<TargetsCard wellId="well-1" wellName="Mesa Verde Unit # 5" completions={one} />, canAll)

    await userEvent.click(within(await card()).getByRole('button', { name: 'Add a target' }))
    const dialog = await screen.findByRole('dialog')
    await userEvent.type(within(dialog).getByLabelText('From'), '2026-07-01')
    expect(within(dialog).queryByText(/will end on/)).not.toBeInTheDocument()
    await userEvent.type(within(dialog).getByLabelText('Oil (bbl/day)'), '5')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    expect(await within(dialog).findByText(/This would overlap the target from Sep 1, 2026/)).toBeInTheDocument()
    expect(sent).toHaveLength(1)
  })

  it('edits a target and deletes it from its dialog', async () => {
    const sent = answer()
    renderWithProviders(<TargetsCard wellId="well-1" wellName="Mesa Verde Unit # 5" completions={one} />, canAll)

    const region = await card()
    await userEvent.click(within(region).getByRole('button', { name: 'Edit the target from Jan 1, 2026' }))
    let dialog = await screen.findByRole('dialog', { name: 'Edit target · Mesa Verde Unit # 5' })
    expect(within(dialog).getByLabelText('From')).toHaveValue('2026-01-01')
    expect(within(dialog).getByLabelText('To (optional)')).toHaveValue('2026-06-30')
    expect(within(dialog).getByLabelText('Gas (MCF/day)')).toHaveValue(null)
    const oil = within(dialog).getByLabelText('Oil (bbl/day)')
    await userEvent.clear(oil)
    await userEvent.type(oil, '4.9')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(sent).toHaveLength(1))
    await closed()
    expect(sent[0]).toEqual({ method: 'PUT', path: 't-1', body: { from: '2026-01-01', to: '2026-06-30', oil: 4.9, water: 15, gas: null, comment: '2026 budget' } })

    await userEvent.click(within(region).getByRole('button', { name: 'Edit the target from Sep 1, 2026' }))
    dialog = await screen.findByRole('dialog', { name: 'Edit target · Mesa Verde Unit # 5' })
    await userEvent.click(within(dialog).getByRole('button', { name: 'Delete this target' }))
    await userEvent.click(await within(dialog).findByRole('button', { name: 'Yes, delete it' }))
    await waitFor(() => expect(sent).toHaveLength(2))
    expect(sent[1]).toMatchObject({ method: 'DELETE', path: 't-2' })
  })

  it('names the completion when the well has several', async () => {
    const sent = answer([...targets, target('t-3', '2026-03-01', null, 2, null, null, null, 'comp-2')])
    const two = [...one, { completionId: 'comp-2', name: 'Mesa Verde Unit # 5 · 2 Lateral' }]
    renderWithProviders(<TargetsCard wellId="well-1" wellName="Mesa Verde Unit # 5" completions={two} />, canAll)

    const region = await card()
    expect(within(region).getAllByRole('columnheader')[0]).toHaveTextContent('Completion')
    await userEvent.click(within(region).getByRole('button', { name: 'Add a target' }))
    const dialog = await screen.findByRole('dialog')
    await userEvent.selectOptions(within(dialog).getByLabelText('Completion'), 'comp-2')
    await userEvent.type(within(dialog).getByLabelText('From'), '2026-06-01')
    // Only that completion's targets are in the way.
    expect(within(dialog).getByText('The target that started Mar 1, 2026 will end on May 31, 2026.')).toBeInTheDocument()
    await userEvent.type(within(dialog).getByLabelText('Water (bbl/day)'), '40')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(sent).toHaveLength(1))
    expect(sent[0].path).toBe('comp-2/to-completion')
  })
})
