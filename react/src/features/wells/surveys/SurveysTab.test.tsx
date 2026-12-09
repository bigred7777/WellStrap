import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { answerWellDetail, wellDetail, wellDetailWith } from '../detail/testData'
import { canEdit, viewOnly } from '../testData'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import type { SurveyDetail } from './api'
import { SurveysTab } from './SurveysTab'
import { pathPoints, survey, surveyDetail, wellPath } from './testData'

const at = { route: '/wells/well-1/surveys' }
const canAll = { grantedPolicies: { ...canEdit.grantedPolicies, 'WellStrap.Wells.Delete': true }, ...at }

/** Wellbore 1 with a definitive MWD, a plan and an older gyro; total depth past the last station. */
function surveyed() {
  return wellDetailWith((detail) => {
    const bore = detail.wellbores[0]
    bore.totalDepth = 13520
    bore.surveys = [
      survey('sv-1', { isDefinitive: true, stationCount: 76, deepestStation: 13400 }),
      survey('sv-gyro', { type: 2, surveyDate: '2025-02-20', stationCount: 15, deepestStation: 7400 }),
      survey('sv-plan', { type: 4, surveyDate: '2025-01-30', stationCount: 76, deepestStation: 13400 }),
    ]
    bore.path = wellPath()
  })
}

function answerSurveys(details: Record<string, SurveyDetail>) {
  const asked: string[] = []
  server.use(
    http.get('*/api/app/well-detail/well-1/survey/:surveyId', ({ params }) => {
      asked.push(params.surveyId as string)
      return HttpResponse.json(details[params.surveyId as string])
    }),
    http.get('*/api/app/wells/well-1', () => HttpResponse.json({ id: 'well-1', wellbores: [{ id: 'wb-1', kickOffPoint: 7400, endOfCurve: 8350 }] })),
  )
  return asked
}

const cells = (row: HTMLElement) => within(row).getAllByRole('cell').map((x) => x.textContent)

describe('SurveysTab', () => {
  it('lists each wellbore\'s surveys newest first and says which is definitive', async () => {
    answerWellDetail(surveyed())
    answerSurveys({ 'sv-1': surveyDetail() })
    renderWithProviders(<SurveysTab />, { ...viewOnly, ...at })

    const section = await screen.findByRole('region', { name: 'Wellbore 1 · Original hole' })
    const rows = within(within(section).getByRole('table', { name: 'Surveys of wellbore 1' })).getAllByRole('row')
    expect(within(rows[0]).getAllByRole('columnheader').map((x) => x.textContent)).toEqual(['Date', 'Type', 'Company', 'Stations', 'Deepest (ft MD)', ''])
    expect(cells(rows[1])).toEqual(['Mar 14, 2025', 'MWD', 'Ridgeline Directional', '76', '13,400.00', 'Definitive'])
    expect(cells(rows[2]).slice(0, 2)).toEqual(['Feb 20, 2025', 'Gyro'])
    expect(cells(rows[3])).toEqual(['Jan 30, 2025', 'Plan', 'Ridgeline Directional', '76', '13,400.00', 'drawn dashed'])
    // Nobody who only reads is offered a change.
    expect(screen.queryByRole('button', { name: /Add a survey|Stations|Header|Delete|Make definitive/ })).not.toBeInTheDocument()
  })

  it('says so when a well has no surveys', async () => {
    answerWellDetail(wellDetail())
    renderWithProviders(<SurveysTab />, { ...viewOnly, ...at })
    expect(await screen.findByText(/No directional surveys are recorded for this well yet\./)).toBeInTheDocument()
    expect(screen.getByText('None recorded.')).toBeInTheDocument()
  })

  it('shows the definitive survey first: its summary, plots and stations', async () => {
    answerWellDetail(surveyed())
    const asked = answerSurveys({ 'sv-1': surveyDetail({ planPoints: pathPoints() }) })
    renderWithProviders(<SurveysTab />, { ...viewOnly, ...at })

    const chosen = await screen.findByRole('region', { name: 'MWD · Mar 14, 2025' })
    expect(asked).toEqual(['sv-1'])
    const facts = await within(chosen).findByRole('list', { name: 'Summary' })
    // What was entered by hand comes with the well itself, a moment later.
    await within(facts).findByText('entered: 7,400.00 ft')
    expect(within(facts).getAllByRole('listitem').map((x) => x.textContent)).toEqual([
      'Deepest station13,400.00 ft MD',
      'TVD there7,972.96 ft',
      'Greatest inclination90.00° at 8,300.00 ft',
      'Greatest dogleg10.00°/100 ft at 7,500.00 ft',
      'Kicks off about7,500.00 ftentered: 7,400.00 ft',
      'Lands about8,300.00 ftentered: 8,350.00 ft',
      'Lateral length5,100.00 ft',
      'Vertical section azimuth0.00° (calculated) · True north',
    ])
    expect(within(chosen).getByText('Total depth is 13,520.00 ft, 120.00 ft beyond the last station. Positions below 13,400.00 ft are projected along the last direction and marked.')).toBeInTheDocument()
    expect(within(chosen).getByRole('img', { name: /^Section view\./ })).toBeInTheDocument()
    expect(within(chosen).getByRole('img', { name: /^Plan view\./ })).toBeInTheDocument()
    expect(within(chosen).getByText(/Dashed: the plan\./)).toBeInTheDocument()

    const rows = within(within(chosen).getByRole('table', { name: 'Stations' })).getAllByRole('row')
    expect(within(rows[0]).getAllByRole('columnheader').map((x) => x.textContent)).toEqual([
      'MD (ft)', 'Incl (°)', 'Azim (°)', 'Course (ft)', 'TVD (ft)', 'North (ft)', 'East (ft)', 'V. section (ft)', 'Dogleg (°/100 ft)',
    ])
    expect(cells(rows[3])).toEqual(['7,500.00', '10.00', '0.00', '100.00', '7,499.49', '8.70', '0.00', '8.70', '10.00'])
    expect(rows).toHaveLength(5)
  })

  it('shows another survey when it is chosen', async () => {
    answerWellDetail(surveyed())
    const asked = answerSurveys({
      'sv-1': surveyDetail(),
      'sv-gyro': surveyDetail({ survey: survey('sv-gyro', { type: 2, surveyDate: '2025-02-20', verticalSectionAzimuth: 12 }), verticalSectionAzimuth: 12, verticalSectionAzimuthWasGiven: true }),
    })
    renderWithProviders(<SurveysTab />, { ...viewOnly, ...at })

    await screen.findByRole('region', { name: 'MWD · Mar 14, 2025' })
    await userEvent.click(screen.getByRole('button', { name: 'Show the Gyro survey of Feb 20, 2025' }))
    const chosen = await screen.findByRole('region', { name: 'Gyro · Feb 20, 2025' })
    expect(asked).toEqual(['sv-1', 'sv-gyro'])
    expect(await within(chosen).findByText('12.00° · True north')).toBeInTheDocument()
    expect(screen.queryByRole('region', { name: 'MWD · Mar 14, 2025' })).not.toBeInTheDocument()
  })

  it('shows depths and no plots for an inclination-only survey, and says why', async () => {
    answerWellDetail(
      wellDetailWith((detail) => {
        detail.wellbores[0].surveys = [survey('sv-1', { type: 3, isDefinitive: true })]
      }),
    )
    const none = surveyDetail()
    answerSurveys({
      'sv-1': {
        ...none,
        survey: survey('sv-1', { type: 3, isDefinitive: true }),
        hasPositions: false,
        stations: none.stations.map((x) => ({ ...x, azimuth: null, north: null, east: null, verticalSection: null, closureDistance: null, closureDirection: null, doglegSeverity: null })),
        points: [],
      },
    })
    renderWithProviders(<SurveysTab />, { ...viewOnly, ...at })

    const chosen = await screen.findByRole('region', { name: 'Inclination only · Mar 14, 2025' })
    expect(await within(chosen).findByText(/This survey measured no direction, so there is no map of the hole to draw\./)).toBeInTheDocument()
    expect(within(chosen).queryByRole('img')).not.toBeInTheDocument()
    const rows = within(within(chosen).getByRole('table', { name: 'Stations' })).getAllByRole('row')
    expect(within(rows[0]).getAllByRole('columnheader').map((x) => x.textContent)).toEqual(['MD (ft)', 'Incl (°)', 'Course (ft)', 'TVD (ft)'])
    expect(cells(rows[3])).toEqual(['7,500.00', '10.00', '100.00', '7,499.49'])
  })

  it('offers changes to someone who may make them, and makes a survey definitive', async () => {
    answerWellDetail(surveyed())
    answerSurveys({ 'sv-1': surveyDetail() })
    const made: string[] = []
    server.use(
      http.post('*/api/app/well-detail/well-1/make-survey-definitive/:surveyId', ({ params }) => {
        made.push(params.surveyId as string)
        return HttpResponse.json(surveyed())
      }),
    )
    renderWithProviders(<SurveysTab />, canAll)

    const table = await screen.findByRole('table', { name: 'Surveys of wellbore 1' })
    const [, definitive, gyro, plan] = within(table).getAllByRole('row')
    expect(within(definitive).queryByRole('button', { name: 'Make definitive' })).not.toBeInTheDocument()
    expect(within(plan).queryByRole('button', { name: 'Make definitive' })).not.toBeInTheDocument()
    for (const row of [definitive, gyro, plan]) {
      expect(within(row).getByRole('button', { name: 'Header' })).toBeInTheDocument()
      expect(within(row).getByRole('button', { name: 'Stations' })).toBeInTheDocument()
      expect(within(row).getByRole('button', { name: 'Delete' })).toBeInTheDocument()
    }

    await userEvent.click(within(gyro).getByRole('button', { name: 'Make definitive' }))
    await waitFor(() => expect(made).toEqual(['sv-gyro']))
    await userEvent.click(screen.getByRole('button', { name: 'Add a survey' }))
    expect(await screen.findByRole('dialog', { name: 'Add a survey' })).toBeInTheDocument()
  })

  it('asks before deleting a survey', async () => {
    answerWellDetail(surveyed())
    answerSurveys({ 'sv-1': surveyDetail() })
    const deleted: string[] = []
    server.use(
      http.delete('*/api/app/well-detail/well-1/survey/:surveyId', ({ params }) => {
        deleted.push(params.surveyId as string)
        return HttpResponse.json(wellDetail())
      }),
    )
    renderWithProviders(<SurveysTab />, canAll)

    const table = await screen.findByRole('table', { name: 'Surveys of wellbore 1' })
    await userEvent.click(within(within(table).getAllByRole('row')[3]).getByRole('button', { name: 'Delete' }))
    const ask = await screen.findByRole('dialog', { name: 'Delete this survey?' })
    expect(ask).toHaveTextContent('The Plan survey of Jan 30, 2025 and its 76 stations will be deleted.')
    expect(deleted).toEqual([])
    await userEvent.click(within(ask).getByRole('button', { name: 'Delete' }))
    await waitFor(() => expect(deleted).toEqual(['sv-plan']))
  })
})
