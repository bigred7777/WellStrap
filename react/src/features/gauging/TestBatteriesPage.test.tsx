import { screen, within } from '@testing-library/react'
import { http, HttpResponse } from 'msw'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { TestBatteriesPage } from './TestBatteriesPage'
import { viewOnly } from './testData'
import type { TestBattery } from './testsApi'

const battery = (name: string, overrides: Partial<TestBattery> = {}): TestBattery => ({
  id: `bat-${name.toLowerCase().replace(/\s+/g, '-')}`, name, routeName: 'North route', wellCount: 6, testedRecently: 6, latestTest: '2026-12-01', ...overrides,
})

const answer = (items: TestBattery[]) => server.use(http.get('*/api/app/well-tests/batteries', () => HttpResponse.json({ items })))
const cells = (row: HTMLElement) => within(row).getAllByRole('cell').map((x) => x.textContent)

describe('TestBatteriesPage', () => {
  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['Date'] })
    vi.setSystemTime(new Date('2026-12-08T15:00:00Z'))
  })
  afterEach(() => vi.useRealTimers())

  it('lists batteries by route with their wells and how recently they were tested', async () => {
    answer([
      battery('Mesa Verde Central'),
      battery('Cottonwood North', { wellCount: 4, testedRecently: 1, latestTest: '2026-10-02' }),
      battery('Dry Fork Battery', { routeName: null, wellCount: 0, testedRecently: 0, latestTest: null }),
    ])
    renderWithProviders(<TestBatteriesPage />, { ...viewOnly, route: '/gauging/tests' })

    const rows = await screen.findAllByRole('row')
    expect(within(rows[0]).getAllByRole('columnheader').map((x) => x.textContent)).toEqual(['Battery', 'Producing wells', 'Tested recently', 'Latest test'])
    expect(rows[1]).toHaveTextContent('North route')
    expect(cells(rows[2])).toEqual(['Mesa Verde Central', '6', '6 of 6', 'Dec 1, 2026'])
    expect(cells(rows[3])).toEqual(['Cottonwood North', '4', '1 of 4', 'Oct 2, 2026'])
    expect(rows[4]).toHaveTextContent('No route')
    expect(cells(rows[5])).toEqual(['Dry Fork Battery', '0', '—', 'never'])
    // A battery opens today's test sheet.
    expect(screen.getByRole('link', { name: 'Mesa Verde Central' })).toHaveAttribute('href', '/gauging/tests/bat-mesa-verde-central/2026-12-08')
  })

  it('switches between the three views of gauging', async () => {
    answer([])
    renderWithProviders(<TestBatteriesPage />, { ...viewOnly, route: '/gauging/tests' })

    const links = within(await screen.findByRole('navigation', { name: 'Gauging views' })).getAllByRole('link')
    expect(links.map((x) => [x.textContent, x.getAttribute('href')])).toEqual([
      ['Batteries', '/gauging'], ['Well tests', '/gauging/tests'], ['Injection', '/gauging/injection'],
    ])
    expect(links.filter((x) => x.getAttribute('aria-current') === 'page').map((x) => x.textContent)).toEqual(['Well tests'])
    expect(await screen.findByText('There are no active batteries.')).toBeInTheDocument()
  })
})
