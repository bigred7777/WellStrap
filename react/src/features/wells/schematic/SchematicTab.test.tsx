import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it, vi } from 'vitest'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import type { WellDetail } from '../detail/api'
import { wellDetail, wellDetailWith } from '../detail/testData'
import { todayIso } from '../format'
import { point, wellPath } from '../surveys/testData'
import { overview, viewOnly } from '../testData'
import { SchematicTab } from './SchematicTab'
import { parseSchematicSearch } from './search'

/** Answers the well and its detail, and records the dates the detail was asked for. */
function answer(detail: WellDetail | ((asOf: string | null) => WellDetail) = wellDetail()) {
  const asked: (string | null)[] = []
  server.use(
    http.get('*/api/app/wells/well-1', () => HttpResponse.json(overview())),
    http.get('*/api/app/well-detail/well-1', ({ request }) => {
      const asOf = new URL(request.url).searchParams.get('asOf')
      asked.push(asOf)
      return HttpResponse.json(typeof detail === 'function' ? detail(asOf) : detail)
    }),
  )
  return asked
}

const show = (search = '') => renderWithProviders(<SchematicTab />, { ...viewOnly, route: `/wells/well-1/schematic${search}` })
const drawing = () => screen.findByRole('group', { name: /^Schematic of/ })
const searchOf = (view: ReturnType<typeof show>) => view.router.state.location.search as Record<string, unknown>

/** The fixture well with a sidetrack that names the first wellbore as its parent. */
const withSidetrack = () =>
  wellDetailWith((detail) => {
    const first = detail.wellbores[0]
    detail.wellbores.push({
      ...first,
      id: 'wb-2',
      number: 2,
      name: 'Sidetrack 1',
      totalDepth: 9400,
      plugBackDepth: null,
      kickOffPoint: 5000,
      parentWellboreId: 'wb-1',
      strings: [],
      cementJobs: [],
      plugs: [],
      formationTops: [],
      holeSections: [{ id: 'st-hole', wellboreId: 'wb-2', top: 5000, bottom: 9400, diameter: 4.75, comments: null }],
      completions: [],
    })
  })

describe('SchematicTab', () => {
  it('draws the first wellbore and names every item', async () => {
    const asked = answer()
    show()

    const svg = await drawing()
    expect(svg).toHaveAccessibleName('Schematic of Wellbore 1 · Original hole')
    const names = within(svg).getAllByRole('button').map((x) => x.getAttribute('aria-label'))
    expect(names).toEqual([
      'San Andres top at 4,700 ft',
      'Hole 12.25 in, 0 to 500 ft',
      'Hole 7.875 in, 500 to 8,600 ft',
      'Cement, 0 to 500 ft',
      'Surface casing, 0 to 498.5 ft',
      'Float shoe at 498.5 ft (Surface casing)',
      'Production casing, 0 to 8,398.5 ft',
      'Float shoe at 8,398.5 ft (Production casing)',
      'Closed perforations, 8,320 to 8,380 ft',
      'Open perforations, 8,450 to 8,500 ft',
      'Cast iron bridge plug at 8,300 to 8,302 ft',
      'Tubing, 0 to 8,100 ft',
      'Packer at 8,100 ft (Tubing)',
      'Rods, 0 to 8,050 ft',
      'Fluid level at 6,200 ft on Oct 1, 2026',
      'Plug-back depth 8,550 ft',
      'Total depth 8,600 ft',
    ])
    // Today is asked for without a date; the pulled tubing and the removed plug are not drawn.
    expect(asked).toEqual([null])
    expect(svg).toHaveAttribute('viewBox', '0 0 820 1100')
    expect(screen.getByText(/^Depths are measured depths/).textContent).toBe(
      'Depths are measured depths in feet from kelly bushing, as recorded. Kelly bushing 14 ft above ground. The well is drawn straight; widths are in proportion to diameter.',
    )
    expect(screen.queryByRole('status')).not.toBeInTheDocument()
  })

  it('hides the wellbore selector for a single wellbore and switches wellbores through the address', async () => {
    answer()
    const single = show()
    await drawing()
    expect(screen.queryByLabelText('Wellbore')).not.toBeInTheDocument()
    single.unmount()

    answer(withSidetrack())
    const view = show('?from=100&to=900')
    await drawing()
    const choice = screen.getByLabelText('Wellbore')
    expect(within(choice).getAllByRole('option').map((x) => x.textContent)).toEqual(['Wellbore 1 · Original hole', 'Wellbore 2 · Sidetrack 1'])

    await userEvent.selectOptions(choice, 'Wellbore 2 · Sidetrack 1')
    const svg = await screen.findByRole('group', { name: 'Schematic of Wellbore 2 · Sidetrack 1' })
    // Its own hole, the parent's casing above the kick-off point, and the window; the zoom is dropped.
    expect(searchOf(view)).toEqual({ wellbore: 'wb-2' })
    expect(within(svg).getByRole('button', { name: 'Hole 4.75 in, 5,000 to 9,400 ft' })).toBeInTheDocument()
    expect(within(svg).getByRole('button', { name: 'Production casing, 0 to 5,000 ft (parent wellbore)' })).toHaveAttribute('data-muted', 'true')
    expect(within(svg).getByRole('button', { name: 'Sidetrack window 5,000 ft' })).toBeInTheDocument()
    expect(within(svg).queryByRole('button', { name: /^Tubing/ })).not.toBeInTheDocument()
  })

  it('asks the server for the "as of" date and says which date is shown', async () => {
    const earlier = wellDetailWith((detail) => {
      detail.asOf = '2015-06-01'
      const strings = detail.wellbores[0].completions[0].strings
      strings.forEach((x) => (x.isInHole = x.id === 'str-tbg-old'))
    })
    const asked = answer((asOf) => (asOf ? earlier : wellDetail()))
    const view = show()
    await drawing()
    expect(screen.getByLabelText('As of')).toHaveValue(todayIso())
    expect(screen.getByLabelText('As of')).toHaveAttribute('max', todayIso())

    fireEvent.change(screen.getByLabelText('As of'), { target: { value: '2015-06-01' } })

    expect(await screen.findByRole('button', { name: 'Tubing, 0 to 8,000 ft' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Tubing, 0 to 8,100 ft' })).not.toBeInTheDocument()
    expect(asked).toEqual([null, '2015-06-01'])
    expect(searchOf(view)).toEqual({ asOf: '2015-06-01' })
    expect(screen.getByRole('status')).toHaveTextContent('Showing the well as of Jun 1, 2015.')

    await userEvent.click(screen.getByRole('button', { name: 'Back to today' }))
    expect(await screen.findByRole('button', { name: 'Tubing, 0 to 8,100 ft' })).toBeInTheDocument()
    expect(searchOf(view)).toEqual({})
    expect(screen.queryByRole('status')).not.toBeInTheDocument()
  })

  it('refuses an "as of" date after today', async () => {
    const asked = answer()
    show('?asOf=2999-01-01')
    await drawing()

    // A date after today in the address is ignored, and typing one changes nothing.
    expect(asked).toEqual([null])
    expect(screen.getByLabelText('As of')).toHaveValue(todayIso())
    fireEvent.change(screen.getByLabelText('As of'), { target: { value: '2999-01-01' } })
    fireEvent.change(screen.getByLabelText('As of'), { target: { value: '' } })
    expect(screen.getByLabelText('As of')).toHaveValue(todayIso())
    expect(screen.queryByRole('status')).not.toBeInTheDocument()
    expect(asked).toEqual([null])
    expect(parseSchematicSearch({ asOf: '2999-01-01' })).toEqual({})
    expect(parseSchematicSearch({ asOf: 'yesterday', from: '-5', to: 'deep', closed: 'yes', wellbore: ' ' })).toEqual({})
    expect(parseSchematicSearch({ asOf: '2020-02-03', from: '100', to: 250.5, closed: 'false', wellbore: 'wb-2' })).toEqual({
      asOf: '2020-02-03', from: 100, to: 250.5, closed: false, wellbore: 'wb-2',
    })
  })

  it('says nothing was in the hole on that date', async () => {
    answer(
      wellDetailWith((detail) => {
        detail.asOf = '2005-01-01'
        const bore = detail.wellbores[0]
        bore.strings.forEach((x) => (x.isInHole = false))
        bore.plugs.forEach((x) => (x.isInHole = false))
        bore.completions[0].strings.forEach((x) => (x.isInHole = false))
        bore.completions[0].perforations.forEach((x) => (x.isOpen = false))
      }),
    )
    show('?asOf=2005-01-01')

    const svg = await drawing()
    expect(screen.getByText('No strings, plugs or open perforations were in the hole on Jan 1, 2005.')).toBeInTheDocument()
    // The hole itself has no date, so it is still drawn.
    expect(within(svg).getByRole('button', { name: 'Hole 7.875 in, 500 to 8,600 ft' })).toBeInTheDocument()
    expect(within(svg).queryByRole('button', { name: /casing|Tubing|Rods|plug/ })).not.toBeInTheDocument()
  })

  it('says nothing is recorded and links to the Strings and Hole tabs', async () => {
    answer(
      wellDetailWith((detail) => {
        const bore = detail.wellbores[0]
        Object.assign(bore, { totalDepth: null, plugBackDepth: null, strings: [], holeSections: [], cementJobs: [], plugs: [], formationTops: [] })
        bore.completions[0] = { ...bore.completions[0], strings: [], perforations: [], fluidLevels: [] }
      }),
    )
    show()

    expect(await screen.findByText('Nothing is recorded for this wellbore yet, so there is nothing to draw.')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Strings' })).toHaveAttribute('href', '/wells/well-1/strings')
    expect(screen.getByRole('link', { name: 'Hole and cement' })).toHaveAttribute('href', '/wells/well-1/hole')
    expect(screen.queryByRole('group', { name: /^Schematic of/ })).not.toBeInTheDocument()
  })

  it('zooms to the From and To depths and "Fit" clears them', async () => {
    answer()
    const view = show()
    const svg = await drawing()
    expect(screen.getByRole('button', { name: 'Fit' })).toBeDisabled()

    await userEvent.type(screen.getByLabelText('From (ft)'), '8000')
    await userEvent.type(screen.getByLabelText('To (ft)'), '8600{Enter}')

    await waitFor(() => expect(searchOf(view)).toEqual({ from: 8000, to: 8600 }))
    // Only what crosses 8,000 to 8,600 ft is left.
    expect(within(svg).queryByRole('button', { name: 'Surface casing, 0 to 498.5 ft' })).not.toBeInTheDocument()
    expect(within(svg).queryByRole('button', { name: /Fluid level/ })).not.toBeInTheDocument()
    expect(within(svg).getByRole('button', { name: 'Open perforations, 8,450 to 8,500 ft' })).toBeInTheDocument()
    expect(within(svg).getByRole('button', { name: 'Production casing, 0 to 8,398.5 ft' })).toBeInTheDocument()
    expect(screen.getByLabelText('From (ft)')).toHaveValue(8000)

    await userEvent.click(screen.getByRole('button', { name: 'Fit' }))
    await waitFor(() => expect(searchOf(view)).toEqual({}))
    expect(within(svg).getByRole('button', { name: 'Surface casing, 0 to 498.5 ft' })).toBeInTheDocument()
    expect(screen.getByLabelText('From (ft)')).toHaveValue(null)
  })

  it('zooms about the pointer with Ctrl and the wheel, and leaves the plain wheel to scroll the page', async () => {
    answer()
    const view = show()
    const svg = await drawing()

    // The plain wheel does nothing here, and is not stopped from scrolling the page.
    expect(fireEvent.wheel(svg, { deltaY: -100 })).toBe(true)
    expect(searchOf(view)).toEqual({})

    // In the test page the drawing has no size, so the middle is taken: 4,300 ft of 8,600.
    expect(fireEvent.wheel(svg, { deltaY: -100, ctrlKey: true })).toBe(false)
    await waitFor(() => expect(searchOf(view)).toEqual({ from: 860, to: 7740 }))

    fireEvent.wheel(svg, { deltaY: 100, ctrlKey: true })
    fireEvent.wheel(svg, { deltaY: 100, ctrlKey: true })
    await waitFor(() => expect(searchOf(view)).toEqual({}))
  })

  it('hides closed perforations when the box is cleared', async () => {
    answer()
    const view = show()
    const svg = await drawing()
    const closed = within(svg).getByRole('button', { name: 'Closed perforations, 8,320 to 8,380 ft' })
    expect(closed).toHaveAttribute('data-muted', 'true')
    expect(screen.getByLabelText('Show closed perforations')).toBeChecked()

    await userEvent.click(screen.getByLabelText('Show closed perforations'))

    await waitFor(() => expect(within(svg).queryByRole('button', { name: /^Closed perforations/ })).not.toBeInTheDocument())
    expect(within(svg).getByRole('button', { name: 'Open perforations, 8,450 to 8,500 ft' })).toBeInTheDocument()
    expect(searchOf(view)).toEqual({ closed: false })
  })

  it('selects an item by click and by Enter and shows its facts', async () => {
    answer()
    show()
    const svg = await drawing()
    const panel = screen.getByRole('region', { name: 'Details' })
    expect(panel).toHaveTextContent('Choose anything on the drawing')

    const packer = within(svg).getByRole('button', { name: 'Packer at 8,100 ft (Tubing)' })
    expect(packer).toHaveAttribute('aria-pressed', 'false')
    await userEvent.click(packer)
    expect(packer).toHaveAttribute('aria-pressed', 'true')
    expect(within(panel).getByRole('heading', { name: 'Packer at 8,100 ft (Tubing)' })).toBeInTheDocument()
    const facts = within(panel).getAllByRole('term').map((term) => `${term.textContent}: ${term.nextElementSibling?.textContent}`)
    expect(facts).toEqual([
      'Component: Packer', 'String: Tubing', 'Run: Aug 12, 2019', 'Set at: 8,107.2 ft', 'Interval: 8,100 to 8,107.2 ft', 'Quantity: 1',
      'Length: 7.2 ft', 'Outside diameter: 4.625 in', 'Make and model: Baker AS-1X',
    ])

    // Every item can be reached and chosen from the keyboard.
    const plug = within(svg).getByRole('button', { name: 'Cast iron bridge plug at 8,300 to 8,302 ft' })
    expect(plug).toHaveAttribute('tabindex', '0')
    plug.focus()
    await userEvent.keyboard('{Enter}')
    expect(plug).toHaveAttribute('aria-pressed', 'true')
    expect(packer).toHaveAttribute('aria-pressed', 'false')
    expect(within(panel).getByText('Set above the old perforations.')).toBeInTheDocument()
  })

  it('links the selected item to the tab it is edited on', async () => {
    answer()
    show()
    const svg = await drawing()
    const panel = screen.getByRole('region', { name: 'Details' })
    const cases: [string, string, string][] = [
      ['Production casing, 0 to 8,398.5 ft', 'Open on the Strings tab', '/wells/well-1/strings'],
      ['Cement, 0 to 500 ft', 'Open on the Hole and cement tab', '/wells/well-1/hole'],
      ['Open perforations, 8,450 to 8,500 ft', 'Open on the Perforations tab', '/wells/well-1/perforations'],
      ['Cast iron bridge plug at 8,300 to 8,302 ft', 'Open on the Plugs and junk tab', '/wells/well-1/plugs'],
      ['San Andres top at 4,700 ft', 'Open on the Formations tab', '/wells/well-1/formations'],
      ['Fluid level at 6,200 ft on Oct 1, 2026', 'Open on the Fluid levels tab', '/wells/well-1/fluid-levels'],
      ['Total depth 8,600 ft', 'Open on the Overview tab', '/wells/well-1'],
    ]

    for (const [item, link, href] of cases) {
      await userEvent.click(within(svg).getByRole('button', { name: item }))
      expect(within(panel).getByRole('link', { name: link })).toHaveAttribute('href', href)
    }
  })

  it('shows a warning marker and the warning text for a flagged record', async () => {
    answer()
    show()
    const svg = await drawing()

    const flagged = within(svg).getByRole('button', { name: 'Open perforations, 8,450 to 8,500 ft' })
    expect(flagged).toHaveAttribute('data-warning', 'true')
    expect(within(svg).getAllByRole('button').filter((x) => x.hasAttribute('data-warning'))).toHaveLength(1)

    await userEvent.click(flagged)
    expect(within(screen.getByRole('region', { name: 'Details' })).getByRole('note')).toHaveTextContent(
      'Perforations at 8,450 to 8,500 ft are outside the casing, which ends at 8,400 ft.',
    )
  })

  it('lists assumed sizes', async () => {
    answer(
      wellDetailWith((detail) => {
        detail.wellbores[0].completions[0].strings[2].components[0].outsideDiameter = null
        detail.wellbores[0].strings[0].components[1].outsideDiameter = null
      }),
    )
    const view = show()
    const svg = await drawing()

    const list = screen.getByRole('region', { name: 'Assumed sizes' })
    expect(within(list).getAllByRole('listitem').map((x) => x.textContent)).toEqual(['Float shoe at 498.5 ft (Surface casing)', 'Rods, 0 to 8,050 ft'])
    expect(within(svg).getByRole('button', { name: 'Rods, 0 to 8,050 ft' })).toHaveAttribute('data-assumed', 'true')
    expect(within(svg).getByRole('button', { name: 'Tubing, 0 to 8,100 ft' })).not.toHaveAttribute('data-assumed')
    view.unmount()

    answer()
    show()
    await drawing()
    expect(screen.queryByRole('region', { name: 'Assumed sizes' })).not.toBeInTheDocument()
  })

  it('shows the same items as a list in depth order', async () => {
    answer()
    show()
    const svg = await drawing()
    const drawn = within(svg).getAllByRole('button').map((x) => x.getAttribute('aria-label'))

    await userEvent.click(screen.getByLabelText('Show as a list'))

    const table = screen.getByRole('table', { name: 'Everything on the schematic' })
    expect(screen.queryByRole('group', { name: /^Schematic of/ })).not.toBeInTheDocument()
    const rows = within(table).getAllByRole('row').slice(1)
    const listed = rows.map((row) => within(row).getAllByRole('cell')[3].textContent)
    expect([...listed].sort()).toEqual([...drawn].sort())
    const tops = rows.map((row) => Number(within(row).getAllByRole('cell')[0].textContent!.replace(/,/g, '')))
    expect(tops).toEqual([...tops].sort((a, b) => a - b))
    expect(within(rows.at(-1)!).getAllByRole('cell').map((x) => x.textContent)).toEqual(['8,600', '', 'Depth', 'Total depth 8,600 ft', ''])
    const perforations = rows.find((row) => row.textContent?.includes('Open perforations'))!
    expect(within(perforations).getAllByRole('cell')[4]).toHaveTextContent('outside the casing')

    // Choosing from the list fills the same panel.
    await userEvent.click(within(table).getByRole('button', { name: 'Rods, 0 to 8,050 ft' }))
    expect(within(screen.getByRole('region', { name: 'Details' })).getByRole('heading', { name: 'Rods, 0 to 8,050 ft' })).toBeInTheDocument()
  })

  it('keeps its view in the address so it can be linked', async () => {
    const asked = answer(withSidetrack())
    show('?wellbore=wb-2&asOf=2022-03-04&from=4000&to=6000&closed=false')

    const svg = await screen.findByRole('group', { name: 'Schematic of Wellbore 2 · Sidetrack 1' })
    expect(asked).toEqual(['2022-03-04'])
    expect(screen.getByLabelText('Wellbore')).toHaveValue('wb-2')
    expect(screen.getByLabelText('As of')).toHaveValue('2022-03-04')
    expect(screen.getByLabelText('From (ft)')).toHaveValue(4000)
    expect(screen.getByLabelText('To (ft)')).toHaveValue(6000)
    expect(screen.getByLabelText('Show closed perforations')).not.toBeChecked()
    expect(screen.getByRole('button', { name: 'Fit' })).toBeEnabled()
    expect(within(svg).queryByRole('button', { name: /^Surface casing/ })).not.toBeInTheDocument()
    expect(within(svg).getByRole('button', { name: 'Sidetrack window 5,000 ft' })).toBeInTheDocument()

    // A wellbore that is not in this well falls back to the first.
    show('?wellbore=not-here')
    expect(await screen.findByRole('group', { name: 'Schematic of Wellbore 1 · Original hole' })).toBeInTheDocument()
  })

  it('offers Print and Download SVG and starts a download named for the well', async () => {
    answer(wellDetailWith((detail) => (detail.asOf = '2026-12-08')))
    const printed = vi.spyOn(window, 'print').mockImplementation(() => {})
    const files: Blob[] = []
    URL.createObjectURL = vi.fn((blob: Blob) => (files.push(blob), 'blob:test'))
    URL.revokeObjectURL = vi.fn()
    const saved: string[] = []
    const click = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
      saved.push(this.download)
    })
    show()
    await drawing()
    await waitFor(() => expect(screen.getByRole('button', { name: 'Download SVG' })).toBeEnabled())

    await userEvent.click(screen.getByRole('button', { name: 'Print' }))
    expect(printed).toHaveBeenCalledTimes(1)

    await userEvent.click(screen.getByRole('button', { name: 'Download SVG' }))
    expect(saved).toEqual(['Arroyo State 14H schematic 2026-12-08.svg'])
    expect(files[0].type).toBe('image/svg+xml')
    const text = await files[0].text()
    expect(text).toContain('<title>Arroyo State # 14H, Wellbore 1 · Original hole, as of 2026-12-08</title>')
    expect(text).toContain('Production casing 5 1/2 in 17 lb/ft at 8,400 ft')
    expect(text).not.toContain('tabindex')
    expect(URL.revokeObjectURL).toHaveBeenCalledWith('blob:test')

    // The list has no picture to save.
    await userEvent.click(screen.getByLabelText('Show as a list'))
    expect(screen.getByRole('button', { name: 'Download SVG' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Print' })).toBeEnabled()
    click.mockRestore()
    printed.mockRestore()
  })

  it('shows the well header only in the print layout', async () => {
    answer(wellDetailWith((detail) => (detail.asOf = '2019-05-06')))
    show('?asOf=2019-05-06')
    await drawing()

    const header = screen.getByTestId('print-header')
    expect(header).toHaveClass('hidden', 'print:block')
    expect(header).toHaveTextContent('Wellbore 1 · Original hole')
    expect(header).toHaveTextContent('Shown as of May 6, 2019')
    // The controls and the details panel stay off the paper.
    expect(screen.getByLabelText('As of').closest('.print\\:hidden')).not.toBeNull()
    expect(screen.getByRole('region', { name: 'Details' })).toHaveClass('print:hidden')
    expect(screen.getByRole('status')).toHaveClass('print:hidden')
  })
})

/** The fixture well with a surveyed path: straight down to 7,400 ft, level by 8,300 ft, last station 8,400 ft, projected to total depth. */
const withPath = (change: (path: ReturnType<typeof wellPath>) => void = () => {}) =>
  wellDetailWith((detail) => {
    const path = wellPath({
      lastStationDepth: 8400,
      points: [
        point(0, 0),
        point(7400, 7400),
        point(7850, 7805.14, 167.82, { inclination: 45 }),
        point(8300, 7972.96, 572.96, { inclination: 90 }),
        point(8400, 7972.96, 672.96, { inclination: 90 }),
        point(8600, 7972.96, 872.96, { inclination: 90, isProjected: true }),
      ],
    })
    change(path)
    detail.wellbores[0].path = path
  })

const factsOf = (panel: HTMLElement) => within(panel).getAllByRole('term').map((term) => `${term.textContent}: ${term.nextElementSibling?.textContent}`)

describe('SchematicTab along the path', () => {
  it('offers the two views only when the wellbore has a path with positions', async () => {
    answer()
    const first = show()
    await drawing()
    expect(screen.queryByRole('group', { name: 'View' })).not.toBeInTheDocument()
    first.unmount()

    answer(withPath((path) => ((path.hasPositions = false), (path.fromInclinationOnly = true))))
    const second = show()
    await drawing()
    expect(screen.queryByRole('group', { name: 'View' })).not.toBeInTheDocument()
    second.unmount()

    answer(withPath())
    show()
    await drawing()
    const view = screen.getByRole('group', { name: 'View' })
    expect(within(view).getByRole('button', { name: 'Straight' })).toHaveAttribute('aria-pressed', 'true')
    expect(within(view).getByRole('button', { name: 'Along the path' })).toHaveAttribute('aria-pressed', 'false')
    expect(screen.getByRole('group', { name: 'Schematic of Wellbore 1 · Original hole' })).toBeInTheDocument()
    expect(screen.getByText(/The well is drawn straight/)).toBeInTheDocument()
  })

  it('lays the same items along the path and keeps the view in the address', async () => {
    answer(withPath())
    const view = show()
    const straight = within(await drawing()).getAllByRole('button').map((x) => x.getAttribute('aria-label'))

    await userEvent.click(screen.getByRole('button', { name: 'Along the path' }))

    const svg = await screen.findByRole('group', { name: 'Schematic of Wellbore 1 · Original hole, along the path' })
    expect(screen.getByRole('button', { name: 'Along the path' })).toHaveAttribute('aria-pressed', 'true')
    expect(within(svg).getAllByRole('button').map((x) => x.getAttribute('aria-label')).sort()).toEqual([...straight].sort())
    expect(searchOf(view)).toEqual({ view: 'path' })
    expect(screen.queryByText(/The well is drawn straight/)).not.toBeInTheDocument()
    expect(screen.getByText(/laid along the definitive survey/)).toHaveTextContent('one scale')
    // The part below the last station is drawn apart and said to be projected.
    expect(svg.querySelector('[data-path="projected"]')).not.toBeNull()
    expect(within(svg).getByText('projected below 8,400 ft')).toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: 'Straight' }))
    expect(await screen.findByRole('group', { name: 'Schematic of Wellbore 1 · Original hole' })).toBeInTheDocument()
    expect(searchOf(view)).toEqual({})
  })

  it('adds the true vertical depth and the inclination to what is selected', async () => {
    answer(withPath())
    show('?view=path')
    const svg = await screen.findByRole('group', { name: /along the path$/ })
    const panel = screen.getByRole('region', { name: 'Details' })

    const packer = within(svg).getByRole('button', { name: 'Packer at 8,100 ft (Tubing)' })
    await userEvent.click(packer)
    expect(packer).toHaveAttribute('aria-pressed', 'true')
    expect(factsOf(panel).slice(-2)).toEqual(['True vertical depth: 7,898 to 7,901 ft', 'Inclination there: 70°'])

    const depth = within(svg).getByRole('button', { name: 'Total depth 8,600 ft' })
    depth.focus()
    await userEvent.keyboard('{Enter}')
    expect(factsOf(panel).slice(-2)).toEqual(['True vertical depth: 7,973 ft (projected)', 'Inclination there: 90°'])

    // Back in the straight view the facts are the recorded ones only.
    await userEvent.click(screen.getByRole('button', { name: 'Straight' }))
    await screen.findByRole('group', { name: 'Schematic of Wellbore 1 · Original hole' })
    expect(factsOf(panel).join()).not.toContain('True vertical depth')
  })

  it('still zooms by depth, lists the items and falls back when there is no path', async () => {
    answer(withPath())
    const first = show('?view=path&from=8000&to=8600')
    const svg = await screen.findByRole('group', { name: /along the path$/ })
    expect(within(svg).queryByRole('button', { name: /^Surface casing/ })).not.toBeInTheDocument()
    expect(within(svg).getByRole('button', { name: 'Packer at 8,100 ft (Tubing)' })).toBeInTheDocument()

    fireEvent.wheel(svg, { ctrlKey: true, deltaY: -100 })
    await waitFor(() => expect(searchOf(first)).toMatchObject({ view: 'path', from: 8060, to: 8540 }))

    await userEvent.click(screen.getByLabelText('Show as a list'))
    const table = screen.getByRole('table', { name: 'Everything on the schematic' })
    await userEvent.click(within(table).getByRole('button', { name: 'Packer at 8,100 ft (Tubing)' }))
    expect(factsOf(screen.getByRole('region', { name: 'Details' })).at(-1)).toBe('Inclination there: 70°')
    first.unmount()

    // A link to the path view of a well with no survey opens the straight view.
    answer()
    show('?view=path')
    expect(await screen.findByRole('group', { name: 'Schematic of Wellbore 1 · Original hole' })).toBeInTheDocument()
    expect(screen.queryByRole('group', { name: 'View' })).not.toBeInTheDocument()
  })

  it('downloads the path drawing with every item named', async () => {
    answer(withPath((path) => path))
    const files: Blob[] = []
    URL.createObjectURL = vi.fn((blob: Blob) => (files.push(blob), 'blob:test'))
    URL.revokeObjectURL = vi.fn()
    const click = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => {})
    show('?view=path')
    await screen.findByRole('group', { name: /along the path$/ })
    await waitFor(() => expect(screen.getByRole('button', { name: 'Download SVG' })).toBeEnabled())

    await userEvent.click(screen.getByRole('button', { name: 'Download SVG' }))
    const text = await files[0].text()
    expect(text).toContain('Wellbore 1 · Original hole, along the path, as of')
    expect(text).toContain('<title>Packer at 8,100 ft (Tubing)</title>')
    expect(text).toContain('Vertical section')
    expect(text).not.toContain('tabindex')
    expect(text).not.toContain('data-path')
    click.mockRestore()
  })

  it('reads the view from the address and drops anything else', () => {
    expect(parseSchematicSearch({ view: 'path' })).toEqual({ view: 'path' })
    expect(parseSchematicSearch({ view: 'sideways' })).toEqual({})
    expect(parseSchematicSearch({ view: 'straight' })).toEqual({})
  })
})
