import { screen, within } from '@testing-library/react'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { overview } from '@/features/wells/testData'
import { columnTypes, reportDates, reportGroups, type ReportColumn } from './api'
import { ReportPage } from './ReportPage'
import { answerReports, canReport, info, result } from './testData'

const column = (key: string, label: string, type: ReportColumn['type'] = columnTypes.text, decimals = 0): ReportColumn => ({ key, label, type, decimals, total: false })
const prePull = info('pre-pull', {
  group: reportGroups.downhole, title: 'Pre-pull', description: 'One page on what is in a well.', dates: reportDates.asOf, filters: [], needsWell: true, groupLabel: 'Section',
  columns: [
    column('item', 'Item'), column('quantity', 'Qty', columnTypes.integer), column('size', 'Size (in)', columnTypes.number, 3),
    column('length', 'Length (ft)', columnTypes.number, 2), column('top', 'Top (ft)', columnTypes.number, 2), column('bottom', 'Bottom (ft)', columnTypes.number, 2),
    column('date', 'Date', columnTypes.date), column('notes', 'Notes'),
  ],
})

const sheetResult = () =>
  result({
    info: prePull,
    filtersText: 'As of Dec 9, 2026 · Arroyo State # 14H',
    groups: [
      { heading: 'Tubing · run Jun 2, 2024', rows: [{ cells: ['Tubing', 186, 2.875, 5840.4, 14, 5854.4, null, null], note: null }, { cells: ['Packer', 1, 5.5, 7.2, 5854.4, 5861.6, null, null], note: null }], subtotals: null, rowCount: 2 },
      { heading: 'Open perforations', rows: [{ cells: ['Completion 1', null, null, null, 5990, 6040, '2019-08-20', '4 shots per foot'], note: null }], subtotals: null, rowCount: 1 },
    ],
    totals: null,
    sheet: {
      heading: 'Arroyo State # 14H',
      subheading: 'As of Dec 9, 2026',
      facts: [{ label: 'Total depth', value: '6,240 ft' }, { label: 'Status', value: 'Active' }],
      sections: [
        { title: 'Casing', emptyText: 'None in the hole.' },
        { title: 'Tubing · run Jun 2, 2024', emptyText: null },
        { title: 'Open perforations', emptyText: null },
        { title: 'Last fluid level', emptyText: 'None recorded.' },
      ],
    },
  })

describe('a report that is a sheet', () => {
  it('lays out the facts and then each section in order, with only the columns that section uses', async () => {
    answerReports(() => sheetResult())
    server.use(http.get('*/api/app/reports', () => HttpResponse.json([prePull])), http.get('*/api/app/wells/well-1', () => HttpResponse.json(overview())))
    renderWithProviders(<ReportPage />, { ...canReport, route: '/reports/pre-pull?wellId=well-1&to=2026-12-09&run=1' })

    const sheet = await screen.findByRole('article', { name: 'Pre-pull · Arroyo State # 14H' })
    expect(within(sheet).getByText('As of Dec 9, 2026')).toBeInTheDocument()
    expect(within(sheet).getAllByRole('term').map((x) => `${x.textContent}: ${x.nextElementSibling?.textContent}`)).toEqual(['Total depth: 6,240 ft', 'Status: Active'])

    const sections = within(sheet).getAllByRole('region')
    expect(sections.map((x) => x.getAttribute('aria-label'))).toEqual(['Casing', 'Tubing · run Jun 2, 2024', 'Open perforations', 'Last fluid level'])
    expect(within(sections[0]).getByText('None in the hole.')).toBeInTheDocument()
    expect(within(sections[0]).queryByRole('table')).not.toBeInTheDocument()

    // Tubing has no dates or notes, so those columns are not drawn there; perforations have no quantity or size.
    expect(within(sections[1]).getAllByRole('columnheader').map((x) => x.textContent)).toEqual(['Item', 'Qty', 'Size (in)', 'Length (ft)', 'Top (ft)', 'Bottom (ft)'])
    expect(within(within(sections[1]).getAllByRole('row')[2]).getAllByRole('cell').map((x) => x.textContent)).toEqual(['Packer', '1', '5.500', '7.20', '5,854.40', '5,861.60'])
    expect(within(sections[2]).getAllByRole('columnheader').map((x) => x.textContent)).toEqual(['Item', 'Top (ft)', 'Bottom (ft)', 'Date', 'Notes'])
    expect(within(sections[3]).getByText('None recorded.')).toBeInTheDocument()

    // It is not also drawn as one long table.
    expect(screen.queryByRole('table', { name: 'Pre-pull' })).not.toBeInTheDocument()
  })
})
