import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { refusal } from '@/features/setup/testData'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import type { WellPartners } from '@/features/setup/partners'
import { PartnersCard } from './PartnersCard'
import { canAll, viewOnly } from './testData'

const row = (id: string, partnerId: string, partnerName: string, workingInterest: number | null, comment: string | null = null, partnerIsActive = true) => ({
  id, partnerId, partnerName, partnerIsActive, workingInterest, comment,
})
const inWell = (overrides: Partial<WellPartners> = {}): WellPartners => ({
  items: [
    row('wp-1', 'p-1', 'Caprock Ridge Energy', 0.625, 'Operator'),
    row('wp-2', 'p-2', 'Llano Estacado Minerals', 0.25),
    row('wp-3', 'p-3', 'Dry Fork Partners LP', 0.125, 'Non-consent on the 2025 workover', false),
    row('wp-4', 'p-4', 'Arroyo Seco Holdings', null),
  ],
  totalWorkingInterest: 1,
  isOver: false,
  ...overrides,
})
const list = [
  { id: 'p-1', name: 'Caprock Ridge Energy', isActive: true, wellCount: 300 },
  { id: 'p-2', name: 'Llano Estacado Minerals', isActive: true, wellCount: 118 },
  { id: 'p-5', name: 'Pecos Bend Royalties', isActive: true, wellCount: 0 },
]

function answer(data: WellPartners = inWell(), refuse?: () => Response) {
  const sent: { method: string; path: string; body: unknown }[] = []
  const record = async ({ request }: { request: Request }) => {
    const text = await request.text()
    sent.push({ method: request.method, path: new URL(request.url).pathname.replace('/api/app/partners/', ''), body: text ? JSON.parse(text) : undefined })
    return refuse?.() ?? HttpResponse.json(data)
  }
  server.use(
    http.get('*/api/app/partners/well-1/for-well', () => HttpResponse.json(data)),
    http.get('*/api/app/partners', () => HttpResponse.json({ items: list })),
    http.post('*/api/app/partners/*', record),
    http.put('*/api/app/partners/*', record),
    http.delete('*/api/app/partners/*', record),
  )
  return sent
}

const card = async () => {
  const region = await screen.findByRole('region', { name: 'Partners' })
  await within(region).findByRole('table')
  return region
}
const closed = () => waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())

describe('PartnersCard', () => {
  it('lists the partners with their interests as percentages and the total', async () => {
    answer()
    renderWithProviders(<PartnersCard wellId="well-1" wellName="Mesa Verde Unit # 5" />, viewOnly)

    const region = await card()
    const rows = within(region).getAllByRole('row').map((x) => within(x).queryAllByRole('cell').map((c) => c.textContent))
    expect(rows.slice(1)).toEqual([
      ['Caprock Ridge Energy', '62.5%', 'Operator'],
      ['Llano Estacado Minerals', '25%', ''],
      ['Dry Fork Partners LP (inactive)', '12.5%', 'Non-consent on the 2025 workover'],
      ['Arroyo Seco Holdings', '', ''],
      ['Total', '100%', ''],
    ])
    expect(within(region).queryByRole('alert')).not.toBeInTheDocument()
    // Seeing is not changing.
    expect(within(region).queryAllByRole('button')).toEqual([])
  })

  it('warns when the interests add up to more than the whole well, and says when there are none', async () => {
    answer(inWell({ totalWorkingInterest: 1.04, isOver: true }))
    const first = renderWithProviders(<PartnersCard wellId="well-1" wellName="Mesa Verde Unit # 5" />, viewOnly)
    expect(within(await card()).getByRole('alert')).toHaveTextContent('These working interests add up to 104%, which is more than the whole well. Check them.')
    first.unmount()

    answer({ items: [], totalWorkingInterest: null, isOver: false })
    renderWithProviders(<PartnersCard wellId="well-1" wellName="Mesa Verde Unit # 5" />, viewOnly)
    expect(await screen.findByText('No partners have been entered for this well.')).toBeInTheDocument()
  })

  it('adds, changes and removes a partner for someone with Edit wells', async () => {
    const sent = answer()
    renderWithProviders(<PartnersCard wellId="well-1" wellName="Mesa Verde Unit # 5" />, canAll)

    const region = await card()
    await userEvent.click(within(region).getByRole('button', { name: 'Add a partner' }))
    let dialog = await screen.findByRole('dialog', { name: 'Add a partner · Mesa Verde Unit # 5' })
    await within(dialog).findByRole('option', { name: 'Pecos Bend Royalties' })
    // Only partners that are not in the well already are offered.
    expect(within(within(dialog).getByLabelText('Partner')).getAllByRole('option').map((x) => x.textContent)).toEqual(['Choose…', 'Pecos Bend Royalties'])
    await userEvent.selectOptions(within(dialog).getByLabelText('Partner'), 'p-5')
    await userEvent.type(within(dialog).getByLabelText('Working interest (0 to 1)'), '0.04')
    await userEvent.type(within(dialog).getByLabelText('Comment'), ' Farm-in ')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(sent).toHaveLength(1))
    await closed()
    expect(sent[0]).toEqual({ method: 'POST', path: 'well-1/to-well', body: { partnerId: 'p-5', workingInterest: 0.04, comment: 'Farm-in' } })

    // Editing keeps the partner, even one that is now inactive.
    await userEvent.click(within(region).getByRole('button', { name: 'Edit Dry Fork Partners LP' }))
    dialog = await screen.findByRole('dialog', { name: 'Dry Fork Partners LP · Mesa Verde Unit # 5' })
    expect(within(dialog).queryByLabelText('Partner')).not.toBeInTheDocument()
    const interest = within(dialog).getByLabelText('Working interest (0 to 1)')
    expect(interest).toHaveValue(0.125)
    await userEvent.clear(interest)
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(sent).toHaveLength(2))
    await closed()
    expect(sent[1]).toEqual({ method: 'PUT', path: 'well-1/in-well/wp-3', body: { partnerId: 'p-3', workingInterest: null, comment: 'Non-consent on the 2025 workover' } })

    await userEvent.click(within(region).getByRole('button', { name: 'Remove Llano Estacado Minerals' }))
    dialog = await screen.findByRole('dialog')
    expect(dialog).toHaveTextContent('The partner stays in your list of partners.')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Remove' }))
    await waitFor(() => expect(sent).toHaveLength(3))
    expect(sent[2]).toMatchObject({ method: 'DELETE', path: 'well-1/from-well/wp-2' })
  })

  it('shows a refusal in the dialog', async () => {
    answer(inWell(), () => refusal('WellStrap:Partners:InterestOutOfRange', 'A working interest is a fraction from 0 to 1.'))
    renderWithProviders(<PartnersCard wellId="well-1" wellName="Mesa Verde Unit # 5" />, canAll)

    await userEvent.click(within(await card()).getByRole('button', { name: 'Edit Caprock Ridge Energy' }))
    const dialog = await screen.findByRole('dialog')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    expect(await within(dialog).findByText('A working interest is a fraction from 0 to 1.')).toBeInTheDocument()
  })
})
