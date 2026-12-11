import { screen, waitFor, within } from '@testing-library/react'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { answerWellInjection, entryCompletion, wellInjection } from '@/features/gauging/entryTestData'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { answerWellDetail, wellDetail } from './detail/testData'
import { overview, viewOnly } from './testData'
import { WellLayout } from './WellLayout'

function wellReturns(well: object) {
  server.use(http.get('*/api/app/wells/well-1', () => HttpResponse.json(well)))
}

const warning = (id: string, tab: string, message: string) => ({
  kind: 1,
  recordType: 'String',
  recordId: id,
  wellboreId: 'wb-1',
  message,
  tab: tab as 'strings',
})

describe('WellLayout', () => {
  it('heads the page with lease, well number, API number and current status', async () => {
    wellReturns(overview())
    answerWellDetail(wellDetail({ warnings: [] }))
    renderWithProviders(<WellLayout />, { ...viewOnly, route: '/wells/well-1' })

    expect(await screen.findByRole('heading', { level: 1, name: 'Arroyo State # 14H' })).toBeInTheDocument()
    const header = screen.getByRole('heading', { level: 1 }).parentElement!
    expect(within(header).getByText('Shut-in')).toBeInTheDocument()
    expect(within(header).getByText('API 30-015-91234')).toBeInTheDocument()
    expect(screen.getByText('Juniper Basin Oil')).toBeInTheDocument()
  })

  it('adds the Tests tab for those who may see gauging', async () => {
    wellReturns(overview())
    answerWellDetail(wellDetail({ warnings: [] }))
    // A producer that never injected: no Injection tab.
    answerWellInjection(wellInjection({ days: [], completions: [entryCompletion(1, { isOffered: false })] }))
    renderWithProviders(<WellLayout />, { grantedPolicies: { 'WellStrap.Wells': true, 'WellStrap.Gauging': true }, route: '/wells/well-1/tests' })

    const links = within(await screen.findByRole('navigation', { name: 'Well' })).getAllByRole('link')
    expect(links.map((x) => x.textContent).slice(7)).toEqual(['Fluid levels', 'Pumping unit', 'Surveys', 'Events', 'Tests'])
    expect(links.at(-1)).toHaveAttribute('href', '/wells/well-1/tests')
    expect(links.at(-1)).toHaveAttribute('aria-current', 'page')
  })

  it('adds the Injection tab on a well that injects, or has readings from when it did', async () => {
    const gauging = { grantedPolicies: { 'WellStrap.Wells': true, 'WellStrap.Gauging': true }, route: '/wells/well-1' }
    const lastTabs = async () =>
      within(await screen.findByRole('navigation', { name: 'Well' })).getAllByRole('link').map((x) => x.textContent).slice(11)

    wellReturns(overview())
    answerWellDetail(wellDetail({ warnings: [] }))
    answerWellInjection(wellInjection({ days: [] }))
    let view = renderWithProviders(<WellLayout />, gauging)
    await waitFor(async () => expect(await lastTabs()).toEqual(['Tests', 'Injection']))
    expect(within(screen.getByRole('navigation', { name: 'Well' })).getAllByRole('link').at(-1)).toHaveAttribute('href', '/wells/well-1/injection')
    view.unmount()

    // Converted back to a producer: the readings are still its record.
    wellReturns(overview())
    answerWellDetail(wellDetail({ warnings: [] }))
    answerWellInjection(wellInjection({ completions: [entryCompletion(1, { isOffered: false })] }))
    view = renderWithProviders(<WellLayout />, gauging)
    await waitFor(async () => expect(await lastTabs()).toEqual(['Tests', 'Injection']))
  })

  it('adds the Production tab for those who may see production, with or without gauging', async () => {
    wellReturns(overview())
    answerWellDetail(wellDetail({ warnings: [] }))
    renderWithProviders(<WellLayout />, { grantedPolicies: { 'WellStrap.Wells': true, 'WellStrap.Production': true }, route: '/wells/well-1/production' })

    const links = within(await screen.findByRole('navigation', { name: 'Well' })).getAllByRole('link')
    await waitFor(() => expect(within(screen.getByRole('navigation', { name: 'Well' })).getAllByRole('link')).toHaveLength(12))
    const last = within(screen.getByRole('navigation', { name: 'Well' })).getAllByRole('link').at(-1)!
    expect(last).toHaveTextContent('Production')
    expect(last).toHaveAttribute('href', '/wells/well-1/production')
    expect(last).toHaveAttribute('aria-current', 'page')
    expect(links.length).toBeGreaterThanOrEqual(8)
  })

  it('shows the eleven tabs and marks the current one', async () => {
    wellReturns(overview())
    answerWellDetail(wellDetail({ warnings: [] }))
    const view = renderWithProviders(<WellLayout />, { ...viewOnly, route: '/wells/well-1/strings' })

    const nav = await screen.findByRole('navigation', { name: 'Well' })
    const links = within(nav).getAllByRole('link')
    expect(links.map((x) => x.textContent)).toEqual([
      'Overview', 'Schematic', 'Strings', 'Hole and cement', 'Perforations', 'Plugs and junk', 'Formations', 'Fluid levels', 'Pumping unit', 'Surveys', 'Events',
    ])
    expect(links.map((x) => x.getAttribute('href'))).toEqual([
      '/wells/well-1', '/wells/well-1/schematic', '/wells/well-1/strings', '/wells/well-1/hole', '/wells/well-1/perforations', '/wells/well-1/plugs',
      '/wells/well-1/formations', '/wells/well-1/fluid-levels', '/wells/well-1/pumping-unit', '/wells/well-1/surveys', '/wells/well-1/events',
    ])
    expect(links.filter((x) => x.getAttribute('aria-current') === 'page').map((x) => x.textContent)).toEqual(['Strings'])
    view.unmount()

    // The overview is current only at the well's own address, not on every tab beneath it.
    wellReturns(overview())
    answerWellDetail(wellDetail({ warnings: [] }))
    renderWithProviders(<WellLayout />, { ...viewOnly, route: '/wells/well-1' })
    const again = within(await screen.findByRole('navigation', { name: 'Well' })).getAllByRole('link')
    expect(again.filter((x) => x.getAttribute('aria-current') === 'page').map((x) => x.textContent)).toEqual(['Overview'])
  })

  it('is the second tab and is marked current at its address', async () => {
    wellReturns(overview())
    answerWellDetail(wellDetail({ warnings: [] }))
    renderWithProviders(<WellLayout />, { ...viewOnly, route: '/wells/well-1/schematic?asOf=2020-01-01' })

    const links = within(await screen.findByRole('navigation', { name: 'Well' })).getAllByRole('link')
    expect(links[1]).toHaveTextContent('Schematic')
    expect(links[1]).toHaveAttribute('href', '/wells/well-1/schematic')
    expect(links.filter((x) => x.getAttribute('aria-current') === 'page').map((x) => x.textContent)).toEqual(['Schematic'])
  })

  it('keeps the well name on paper and leaves the menus off it', async () => {
    wellReturns(overview())
    answerWellDetail()
    renderWithProviders(<WellLayout />, { ...viewOnly, route: '/wells/well-1/schematic' })

    const heading = await screen.findByRole('heading', { level: 1 })
    expect(heading.closest('.print\\:hidden')).toBeNull()
    expect(screen.getByRole('navigation', { name: 'Well' })).toHaveClass('print:hidden')
    expect(screen.getByRole('link', { name: '← Wells' })).toHaveClass('print:hidden')
    expect(screen.getByRole('region', { name: 'Warnings' })).toHaveClass('print:hidden')
  })

  it('shows the warnings with a count on the tab each concerns', async () => {
    wellReturns(overview())
    answerWellDetail(
      wellDetail({
        warnings: [
          warning('s-1', 'strings', 'Production casing ends at 8,660 ft, below the total depth of 8,600 ft.'),
          warning('s-2', 'strings', 'Casing has no outside diameter.'),
          warning('p-1', 'perforations', 'Perforations at 8,450 to 8,500 ft are outside the casing.'),
        ],
      }),
    )
    renderWithProviders(<WellLayout />, { ...viewOnly, route: '/wells/well-1' })

    const banner = await screen.findByRole('region', { name: 'Warnings' })
    expect(within(banner).getByRole('heading', { name: '3 things to check' })).toBeInTheDocument()
    const items = within(banner).getAllByRole('listitem')
    expect(items).toHaveLength(3)
    expect(items[0]).toHaveTextContent('Production casing ends at 8,660 ft, below the total depth of 8,600 ft.')
    expect(within(items[2]).getByRole('link', { name: 'Perforations' })).toHaveAttribute('href', '/wells/well-1/perforations')

    const nav = screen.getByRole('navigation', { name: 'Well' })
    expect(within(within(nav).getByRole('link', { name: /^Strings/ })).getByLabelText('2 warnings')).toHaveTextContent('2')
    expect(within(within(nav).getByRole('link', { name: /^Perforations/ })).getByLabelText('1 warning')).toHaveTextContent('1')
    expect(within(within(nav).getByRole('link', { name: /^Hole and cement/ })).queryByLabelText(/warning/)).not.toBeInTheDocument()
  })

  it('shows no banner when there are no warnings', async () => {
    wellReturns(overview())
    answerWellDetail(wellDetail({ warnings: [] }))
    renderWithProviders(<WellLayout />, { ...viewOnly, route: '/wells/well-1' })

    await screen.findByRole('navigation', { name: 'Well' })
    expect(screen.queryByRole('region', { name: 'Warnings' })).not.toBeInTheDocument()
    expect(screen.queryByLabelText(/warning/)).not.toBeInTheDocument()
  })

  it('still shows the well when its warnings cannot be read', async () => {
    wellReturns(overview())
    server.use(http.get('*/api/app/well-detail/well-1', () => HttpResponse.json({ error: { message: 'No.' } }, { status: 500 })))
    renderWithProviders(<WellLayout />, { ...viewOnly, route: '/wells/well-1' })

    expect(await screen.findByRole('heading', { level: 1, name: 'Arroyo State # 14H' })).toBeInTheDocument()
    expect(screen.getByRole('navigation', { name: 'Well' })).toBeInTheDocument()
  })

  it('shows "Well not found" for an unknown id', async () => {
    server.use(
      http.get('*/api/app/wells/well-1', () =>
        HttpResponse.json({ error: { message: 'There is no entity Well with id = well-1.' } }, { status: 404 }),
      ),
      http.get('*/api/app/well-detail/well-1', () => HttpResponse.json({ error: { message: 'Not found.' } }, { status: 404 })),
    )
    renderWithProviders(<WellLayout />, { ...viewOnly, route: '/wells/well-1' })

    expect(await screen.findByRole('heading', { name: 'Well not found' })).toBeInTheDocument()
    expect(screen.getByText('It may have been deleted, the link may be wrong, or it is not in your access.')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Back to wells' })).toHaveAttribute('href', '/wells')
    expect(screen.queryByRole('navigation', { name: 'Well' })).not.toBeInTheDocument()
  })
  it('has an Events tab, and says on every tab when the well is down', async () => {
    wellReturns(overview({ downSince: '2026-12-08T14:30:00', downEventId: 'ev-1', downSummary: 'Rod part' }))
    answerWellDetail(wellDetail({ warnings: [] }))
    renderWithProviders(<WellLayout />, { ...viewOnly, route: '/wells/well-1' })

    expect(await screen.findByRole('link', { name: 'Events' })).toHaveAttribute('href', '/wells/well-1/events')
    const down = screen.getByRole('link', { name: 'Down since Dec 8, 2026, 2:30 PM · Rod part' })
    expect(down).toHaveAttribute('href', '/wells/well-1/events/ev-1')
  })

  it('says nothing about being down when the well is up', async () => {
    wellReturns(overview())
    answerWellDetail(wellDetail({ warnings: [] }))
    renderWithProviders(<WellLayout />, { ...viewOnly, route: '/wells/well-1' })

    await screen.findByRole('link', { name: 'Events' })
    expect(screen.queryByText(/Down since/)).not.toBeInTheDocument()
  })
})
