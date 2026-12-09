import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { wellDetail } from '../detail/testData'
import { canEdit } from '../testData'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { StationsDialog } from './StationsDialog'
import { survey, surveyDetail } from './testData'

function setUp(detail = surveyDetail(), target = survey('sv-1')) {
  const sent: { stations: object[] }[] = []
  server.use(
    http.get('*/api/app/well-detail/well-1/survey/sv-1', () => HttpResponse.json(detail)),
    http.post('*/api/app/well-detail/well-1/save-survey-stations/sv-1', async ({ request }) => {
      sent.push((await request.json()) as { stations: object[] })
      return HttpResponse.json(wellDetail())
    }),
  )
  let closed = 0
  renderWithProviders(<StationsDialog wellId="well-1" survey={target} onClose={() => closed++} />, canEdit)
  return { sent, closed: () => closed }
}

const empty = () => surveyDetail({ stations: [], summary: null, points: [] })

describe('StationsDialog', () => {
  it('opens a survey that has stations on its grid, and one that has none on the paste box', async () => {
    setUp()
    const dialog = await screen.findByRole('dialog', { name: 'Stations · MWD · Mar 14, 2025' })
    expect(await within(dialog).findByRole('button', { name: 'Grid' })).toHaveAttribute('aria-pressed', 'true')
    expect(within(dialog).getAllByRole('textbox', { name: /Measured depth, row/ }).map((x) => (x as HTMLInputElement).value)).toEqual(['0', '7400', '7500', '8300'])
    expect(within(dialog).getByRole('textbox', { name: 'Azimuth, row 4' })).toHaveValue('355.5')
    expect(within(dialog).getByText('4 stations from 0.00 to 8,300.00 ft.')).toBeInTheDocument()
  })

  it('reads a paste, says what it found, and saves the whole list in depth order', async () => {
    const { sent, closed } = setUp(empty(), survey('sv-1', { stationCount: 0, deepestStation: null }))
    const dialog = await screen.findByRole('dialog')
    expect(await within(dialog).findByRole('button', { name: 'Paste' })).toHaveAttribute('aria-pressed', 'true')
    const save = within(dialog).getByRole('button', { name: 'Save stations' })
    expect(save).toBeDisabled()

    await userEvent.click(within(dialog).getByRole('textbox', { name: 'Stations to paste' }))
    await userEvent.paste('MD\tIncl\tAzim\n7,500\t9.6\t354.7\n0\t0\t0\n7,400\t0\t\n')
    expect(within(dialog).getByText('3 stations from 0.00 to 7,500.00 ft.')).toBeInTheDocument()
    expect(save).toBeEnabled()
    await userEvent.click(save)

    await waitFor(() => expect(closed()).toBe(1))
    expect(sent).toEqual([
      {
        stations: [
          { measuredDepth: 0, inclination: 0, azimuth: 0 },
          { measuredDepth: 7400, inclination: 0, azimuth: null },
          { measuredDepth: 7500, inclination: 9.6, azimuth: 354.7 },
        ],
      },
    ])
  })

  it('lists every line it cannot take and saves nothing until they are fixed', async () => {
    const { sent } = setUp(empty(), survey('sv-1', { stationCount: 0, deepestStation: null }))
    const dialog = await screen.findByRole('dialog')
    const box = await within(dialog).findByRole('textbox', { name: 'Stations to paste' })
    await userEvent.click(box)
    await userEvent.paste('7,400\t0\t0\n7,500\tninety\t355\n7,400\t5\t355\n7,600\t20\t')

    const problems = within(dialog).getByRole('alert')
    expect(problems).toHaveTextContent('4 lines read, 3 need attention. Nothing is saved until they are fixed.')
    expect(problems).toHaveTextContent('Line 2: "ninety" is not a number.')
    expect(problems).toHaveTextContent('Line 3: 7400.00 ft is already in the list (line 1).')
    expect(problems).toHaveTextContent('Line 4: needs an azimuth, since the hole is off vertical there.')
    expect(within(dialog).getByRole('button', { name: 'Save stations' })).toBeDisabled()

    await userEvent.clear(box)
    await userEvent.paste('7,400\t0\t0\n7,500\t9.6\t355')
    expect(within(dialog).queryByRole('alert')).not.toBeInTheDocument()
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save stations' }))
    await waitFor(() => expect(sent).toHaveLength(1))
  })

  it('says that saving replaces the stations the survey has', async () => {
    setUp()
    const dialog = await screen.findByRole('dialog')
    await userEvent.click(await within(dialog).findByRole('button', { name: 'Paste' }))
    await userEvent.click(within(dialog).getByRole('textbox', { name: 'Stations to paste' }))
    await userEvent.paste('0 0 0\n100 1 90')
    expect(within(dialog).getByText('2 stations from 0.00 to 100.00 ft. Saving replaces the 4 stations this survey has.')).toBeInTheDocument()
  })

  it('changes, adds and removes rows on the grid and saves the same shape', async () => {
    const { sent } = setUp()
    const dialog = await screen.findByRole('dialog')
    const inclination = await within(dialog).findByRole('textbox', { name: 'Inclination, row 3' })
    await userEvent.clear(inclination)
    await userEvent.type(inclination, '12.5')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Remove row 2' }))
    await userEvent.click(within(dialog).getByRole('button', { name: 'Add a station' }))
    await userEvent.type(within(dialog).getByRole('textbox', { name: 'Measured depth, row 4' }), '7450')
    await userEvent.type(within(dialog).getByRole('textbox', { name: 'Inclination, row 4' }), '5')

    // The new row is off vertical and has no azimuth yet.
    expect(within(dialog).getByRole('alert')).toHaveTextContent('Row 4: needs an azimuth, since the hole is off vertical there.')
    expect(within(dialog).getByRole('button', { name: 'Save stations' })).toBeDisabled()
    await userEvent.type(within(dialog).getByRole('textbox', { name: 'Azimuth, row 4' }), '0')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save stations' }))

    await waitFor(() => expect(sent).toHaveLength(1))
    expect(sent[0].stations).toEqual([
      { measuredDepth: 0, inclination: 0, azimuth: 0 },
      { measuredDepth: 7450, inclination: 5, azimuth: 0 },
      { measuredDepth: 7500, inclination: 12.5, azimuth: 0 },
      { measuredDepth: 8300, inclination: 90, azimuth: 355.5 },
    ])
  })

  it('does not ask for azimuths on an inclination-only survey', async () => {
    const { sent } = setUp(empty(), survey('sv-1', { type: 3, stationCount: 0, deepestStation: null }))
    const dialog = await screen.findByRole('dialog', { name: 'Stations · Inclination only · Mar 14, 2025' })
    await userEvent.click(await within(dialog).findByRole('textbox', { name: 'Stations to paste' }))
    await userEvent.paste('500\t1.25\n1000\t2')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save stations' }))
    await waitFor(() => expect(sent).toHaveLength(1))
    expect(sent[0].stations).toEqual([
      { measuredDepth: 500, inclination: 1.25, azimuth: null },
      { measuredDepth: 1000, inclination: 2, azimuth: null },
    ])
  })

  it('shows a refusal from the server and stays open', async () => {
    const { closed } = setUp()
    server.use(
      http.post('*/api/app/well-detail/well-1/save-survey-stations/sv-1', () =>
        HttpResponse.json({ error: { code: 'WellStrap:Surveys:DuplicateDepth', message: 'Two stations have the same measured depth.' } }, { status: 403 }),
      ),
    )
    const dialog = await screen.findByRole('dialog')
    await userEvent.click(await within(dialog).findByRole('button', { name: 'Save stations' }))
    expect(await within(dialog).findByText('Two stations have the same measured depth.')).toBeInTheDocument()
    expect(closed()).toBe(0)
  })
})
