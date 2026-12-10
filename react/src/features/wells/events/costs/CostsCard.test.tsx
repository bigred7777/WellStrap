import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { refusal } from '@/features/setup/testData'
import { renderWithProviders } from '@/test/render'
import { canAll, viewOnly } from '../../testData'
import { EventPage } from '../EventPage'
import { EventsTab } from '../EventsTab'
import { answerEvents, eventDetail, wellEvents } from '../testData'
import { answerCosts, editCosts, eventCosts, seeCosts } from './testData'

const at = { route: '/wells/well-1/events/ev-2' }
const granted = (...sets: { grantedPolicies?: object }[] | object[]) => ({
  grantedPolicies: Object.assign({}, ...sets.map((x) => ('grantedPolicies' in x ? x.grantedPolicies : x))) as Record<string, boolean>,
})
const card = async () => {
  const region = await screen.findByRole('region', { name: 'Costs' })
  await within(region).findByText('Spent')
  return region
}
const closed = () => waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
const rowsOf = (table: HTMLElement) => within(table).getAllByRole('row').map((x) => within(x).queryAllByRole('cell').map((c) => c.textContent))

describe('Costs on the event page', () => {
  it('is not there, and is not asked for, without Job costs', async () => {
    answerEvents(wellEvents(), eventDetail({ afeNumber: 'W-2611', expenseClass: 2 }))
    const { asked } = answerCosts()
    renderWithProviders(<EventPage />, { ...canAll, ...at })

    await screen.findByRole('heading', { level: 2, name: 'Pump change' })
    // The class and the number are not money, and are with the rest of the event.
    expect(screen.getByText('Expense class').nextElementSibling).toHaveTextContent('Workover')
    expect(screen.getByText('AFE').nextElementSibling).toHaveTextContent('W-2611')
    expect(screen.queryByRole('region', { name: 'Costs' })).not.toBeInTheDocument()
    expect(asked).toEqual([])
    expect(document.body.textContent).not.toMatch(/\$|28,000/)
  })

  it('shows the AFE, each day with its lines and total, and the spending by item', async () => {
    answerEvents()
    answerCosts()
    renderWithProviders(<EventPage />, { ...granted(viewOnly, seeCosts), ...at })

    const costs = await card()
    expect(within(costs).getByText('AFE W-2611')).toBeInTheDocument()
    const tiles = within(costs).getAllByRole('term').map((x) => `${x.textContent}: ${x.nextElementSibling?.textContent}`)
    expect(tiles).toEqual(['AFE amount: $28,000.00', 'Spent: $13,620.00', 'Remaining: $14,380.00', 'Of the AFE: 48.6%'])
    expect(within(costs).getByRole('progressbar', { name: 'Spent of the AFE' })).toHaveAttribute('aria-valuenow', '48.6')
    expect(within(costs).getByText('AFE W-2611 is also on 1 other event. Across both: $21,940.00 of $28,000.00 spent.')).toBeInTheDocument()

    const lines = rowsOf(within(costs).getByRole('table', { name: 'Cost lines' })).slice(1)
    expect(lines[0]).toEqual(['Jun 2, 2026 · 9.5 h', '$12,395.00'])
    expect(lines[1]).toEqual(['Rig time', 'Llano Well Service', '9.5 h at $350', '3,325.00'])
    expect(lines[6]).toEqual(['Jun 3, 2026 · 3.0 h', '$1,225.00'])
    // A credit is in parentheses.
    expect(lines[10]).toEqual(['Downhole pump', 'Permian Pump & Supply', "Credit for the old pump's core", '(1,200.00)'])
    expect(lines[11]).toEqual(['Total', '$13,620.00'])

    const byItem = rowsOf(within(costs).getByRole('table', { name: 'By expense item' })).slice(1)
    expect(byItem[0]).toEqual(['Downhole pump', '8320', '5,280.00'])
    expect(byItem[6]).toEqual(['Total', '', '$13,620.00'])

    // Seeing is not changing.
    expect(within(costs).queryAllByRole('button')).toEqual([])
  })

  it('says over, in red, when more is spent than the AFE', async () => {
    answerEvents()
    answerCosts(eventCosts({ afeAmount: 12000, remaining: -1620, percentSpent: 113.5, sharedAfe: { eventCount: 3, spent: 21940, budget: 12000, ofVisibleOnly: true } }))
    renderWithProviders(<EventPage />, { ...granted(viewOnly, seeCosts), ...at })

    const costs = await card()
    expect(within(costs).getByText('Over').nextElementSibling).toHaveTextContent('$1,620.00')
    expect(within(costs).queryByText('Remaining')).not.toBeInTheDocument()
    const bar = within(costs).getByRole('progressbar')
    expect(bar).toHaveAttribute('aria-valuenow', '113.5')
    expect(bar.firstElementChild).toHaveClass('bg-red-600')
    expect(bar.firstElementChild).toHaveStyle({ width: '100%' })
    // A limited user is told the figure is of what they can see.
    expect(within(costs).getByText('AFE W-2611 is also on 2 other events you can see. Across the 3 you can see: $21,940.00 of $12,000.00 spent.')).toBeInTheDocument()
  })

  it('shows an event with no AFE and no costs plainly', async () => {
    answerEvents()
    answerCosts(eventCosts({ afeNumber: null, afeAmount: null, spent: 0, remaining: null, percentSpent: null, sharedAfe: null, byExpenseItem: [], days: eventCosts().days.map((x) => ({ ...x, total: 0, lines: [] })) }))
    renderWithProviders(<EventPage />, { ...granted(viewOnly, seeCosts), ...at })

    const costs = await card()
    expect(within(costs).getByText('No AFE')).toBeInTheDocument()
    expect(within(costs).queryByRole('progressbar')).not.toBeInTheDocument()
    expect(within(costs).getAllByRole('term').map((x) => x.textContent)).toEqual(['Spent'])
    expect(within(costs).getByText('No costs have been entered.')).toBeInTheDocument()
  })

  it('lets someone who may edit job costs add, change and delete a line', async () => {
    answerEvents()
    const { sent } = answerCosts()
    renderWithProviders(<EventPage />, { ...granted(viewOnly, editCosts), ...at })

    const costs = await card()
    await userEvent.click(within(costs).getByRole('button', { name: 'Add a cost on Jun 2, 2026' }))
    let dialog = await screen.findByRole('dialog', { name: 'Add a cost · Jun 2, 2026' })
    await within(dialog).findByRole('option', { name: 'Rods' })
    await within(dialog).findByRole('option', { name: 'Permian Pump & Supply' })
    // Only what is active is offered for a new line.
    expect(within(within(dialog).getByLabelText('Expense item')).getAllByRole('option').map((x) => x.textContent)).toEqual(['Choose…', 'Rig time', 'Downhole pump', 'Rods'])
    await userEvent.selectOptions(within(dialog).getByLabelText('Expense item'), 'Downhole pump')
    await userEvent.type(within(dialog).getByLabelText('Amount'), '6,480.00')
    await userEvent.selectOptions(within(dialog).getByLabelText('Service company'), 'co-2')
    await userEvent.type(within(dialog).getByLabelText('Comment'), ' 1.5 in insert pump ')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(sent).toHaveLength(1))
    await closed()
    expect(sent[0]).toEqual({ method: 'POST', path: 'ev-2/cost/day-1', body: { expenseItemId: 'i-2', amount: 6480, serviceCompanyId: 'co-2', comment: '1.5 in insert pump' } })

    // Editing starts from the line, and a credit is typed with a minus sign.
    await userEvent.click(within(costs).getByRole('button', { name: 'Edit Rods, Jun 2, 2026' }))
    dialog = await screen.findByRole('dialog', { name: 'Edit cost · Jun 2, 2026' })
    expect(within(dialog).getByLabelText('Expense item')).toHaveValue('i-3')
    expect(within(dialog).getByLabelText('Amount')).toHaveValue('1140.00')
    await userEvent.clear(within(dialog).getByLabelText('Amount'))
    await userEvent.type(within(dialog).getByLabelText('Amount'), '-50')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(sent).toHaveLength(2))
    await closed()
    expect(sent[1]).toEqual({ method: 'PUT', path: 'ev-2/cost/c-3', body: { expenseItemId: 'i-3', amount: -50, serviceCompanyId: null, comment: null } })

    await userEvent.click(within(costs).getByRole('button', { name: 'Delete Trucking, Jun 2, 2026' }))
    dialog = await screen.findByRole('dialog')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Delete' }))
    await waitFor(() => expect(sent).toHaveLength(3))
    await closed()
    expect(sent[2]).toMatchObject({ method: 'DELETE', path: 'ev-2/cost/c-4' })
  })

  it('keeps a line’s own item and company as choices after they are made inactive', async () => {
    answerEvents()
    answerCosts()
    renderWithProviders(<EventPage />, { ...granted(viewOnly, editCosts), ...at })

    // Trucking is not among the active items the list answers with.
    await userEvent.click(within(await card()).getByRole('button', { name: 'Edit Trucking, Jun 2, 2026' }))
    const dialog = await screen.findByRole('dialog', { name: 'Edit cost · Jun 2, 2026' })
    await within(dialog).findByRole('option', { name: 'Rods' })
    expect(within(dialog).getByLabelText('Expense item')).toHaveValue('i-6')
    expect(within(dialog).getByRole('option', { name: 'Trucking' })).toBeInTheDocument()
  })

  it('does not send what is not an amount, and shows the server’s refusal', async () => {
    answerEvents()
    const { sent } = answerCosts(eventCosts(), () => refusal('WellStrap:JobCosts:InactiveReference', 'The chosen expense item is inactive and cannot be used for a new cost.'))
    renderWithProviders(<EventPage />, { ...granted(viewOnly, editCosts), ...at })

    await userEvent.click(within(await card()).getByRole('button', { name: 'Add a cost on Jun 3, 2026' }))
    const dialog = await screen.findByRole('dialog')
    await userEvent.selectOptions(within(dialog).getByLabelText('Expense item'), await within(dialog).findByRole('option', { name: 'Rods' }))
    for (const [typed, message] of [['12.345', 'An amount is in dollars and cents, like 1,250.00.'], ['0', 'A cost cannot be zero.'], ['10000000', 'An amount is at most 9,999,999.99.']]) {
      await userEvent.clear(within(dialog).getByLabelText('Amount'))
      await userEvent.type(within(dialog).getByLabelText('Amount'), typed)
      await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
      expect(await within(dialog).findByRole('alert')).toHaveTextContent(message)
    }
    expect(sent).toEqual([])

    await userEvent.clear(within(dialog).getByLabelText('Amount'))
    await userEvent.type(within(dialog).getByLabelText('Amount'), '5')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    expect(await within(dialog).findByText('The chosen expense item is inactive and cannot be used for a new cost.')).toBeInTheDocument()
  })

  it('offers a day with no costs a copy of another day’s', async () => {
    answerEvents()
    const full = eventCosts()
    const { sent } = answerCosts(eventCosts({ days: [full.days[0], { ...full.days[1], total: 0, lines: [] }] }))
    renderWithProviders(<EventPage />, { ...granted(viewOnly, editCosts), ...at })

    const costs = await card()
    // Only the empty day is offered a copy.
    expect(within(costs).queryByRole('button', { name: 'Copy costs to Jun 2, 2026' })).not.toBeInTheDocument()
    await userEvent.click(within(costs).getByRole('button', { name: 'Copy costs to Jun 3, 2026' }))
    const dialog = await screen.findByRole('dialog', { name: 'Copy costs to Jun 3, 2026' })
    expect(within(within(dialog).getByLabelText('Copy from')).getAllByRole('option').map((x) => x.textContent)).toEqual(['Jun 2, 2026 · 5 lines · $12,395.00'])
    await userEvent.click(within(dialog).getByRole('button', { name: 'Copy' }))
    await waitFor(() => expect(sent).toHaveLength(1))
    await closed()
    expect(sent[0]).toMatchObject({ method: 'POST', path: 'ev-2/copy-day?dayId=day-2&fromDayId=day-1' })
  })

  it('sets and removes the AFE', async () => {
    answerEvents()
    const { sent } = answerCosts()
    renderWithProviders(<EventPage />, { ...granted(viewOnly, editCosts), ...at })

    const costs = await card()
    await userEvent.click(within(costs).getByRole('button', { name: 'Edit AFE' }))
    let dialog = await screen.findByRole('dialog', { name: 'AFE · Pump change' })
    expect(within(dialog).getByLabelText('AFE number')).toHaveValue('W-2611')
    expect(within(dialog).getByLabelText('AFE amount')).toHaveValue('28000.00')
    await userEvent.clear(within(dialog).getByLabelText('AFE amount'))
    await userEvent.type(within(dialog).getByLabelText('AFE amount'), '30,000')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(sent).toHaveLength(1))
    await closed()
    expect(sent[0]).toEqual({ method: 'POST', path: 'ev-2/set-afe', body: { afeNumber: 'W-2611', afeAmount: 30000 } })

    await userEvent.click(within(costs).getByRole('button', { name: 'Edit AFE' }))
    dialog = await screen.findByRole('dialog', { name: 'AFE · Pump change' })
    await userEvent.click(within(dialog).getByRole('button', { name: 'Remove AFE' }))
    await waitFor(() => expect(sent).toHaveLength(2))
    await closed()
    expect(sent[1].body).toEqual({ afeNumber: null, afeAmount: null })
  })

  it('says how many cost lines go with a day or with the event', async () => {
    answerEvents()
    answerCosts()
    renderWithProviders(<EventPage />, { ...granted(canAll, editCosts), ...at })

    await card()
    await userEvent.click(screen.getByRole('button', { name: 'Delete Jun 2, 2026' }))
    let dialog = await screen.findByRole('dialog')
    expect(dialog).toHaveTextContent('Its 5 cost lines ($12,395.00) are removed with it.')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Cancel' }))

    await userEvent.click(screen.getByRole('button', { name: 'Delete' }))
    dialog = await screen.findByRole('dialog')
    expect(dialog).toHaveTextContent('Its 9 cost lines ($13,620.00) are removed with it.')
  })
})

describe('Cost on the Events tab', () => {
  const columns = () => screen.getAllByRole('columnheader').map((x) => x.textContent)

  it('is a column only for someone who holds Job costs', async () => {
    answerEvents()
    const { asked } = answerCosts()
    const first = renderWithProviders(<EventsTab />, { ...viewOnly, route: '/wells/well-1/events' })
    await screen.findByRole('row', { name: /Pump change/ })
    expect(columns()).not.toContain('Cost')
    expect(asked).toEqual([])
    first.unmount()

    renderWithProviders(<EventsTab />, { ...granted(viewOnly, seeCosts), route: '/wells/well-1/events' })
    await waitFor(() => expect(within(screen.getByRole('row', { name: /Pump change/ })).getByText('$13,620.00')).toBeInTheDocument())
    expect(columns()).toContain('Cost')
    expect(within(screen.getByRole('row', { name: /Breaker tripped/ })).getByText('($150.50)')).toBeInTheDocument()
    // An event with no costs has an empty cell, not a zero.
    expect(within(screen.getByRole('row', { name: /Rod part/ })).queryByText(/\$/)).not.toBeInTheDocument()
  })
})
