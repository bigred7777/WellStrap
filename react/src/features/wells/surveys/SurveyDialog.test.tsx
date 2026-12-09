import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { wellDetailWith } from '../detail/testData'
import { canEdit } from '../testData'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import type { Survey } from './api'
import { SurveyDialog } from './SurveyDialog'
import { survey } from './testData'

const bores = [
  { id: 'wb-1', title: 'Wellbore 1 · Original hole' },
  { id: 'wb-2', title: 'Wellbore 2 · Sidetrack 1' },
]

function setUp(editing?: Survey) {
  const sent: { method: string; path: string; body: Record<string, unknown> }[] = []
  const answer = async ({ request }: { request: Request }) => {
    sent.push({ method: request.method, path: new URL(request.url).pathname, body: (await request.json()) as Record<string, unknown> })
    return HttpResponse.json(
      wellDetailWith((detail) => {
        detail.wellbores[0].surveys = [survey('sv-old'), survey('sv-new', { type: 2 })]
      }),
    )
  }
  server.use(http.post('*/api/app/well-detail/well-1/survey', answer), http.put('*/api/app/well-detail/well-1/survey/sv-old', answer))
  const added: Survey[] = []
  let closed = 0
  renderWithProviders(
    <SurveyDialog wellId="well-1" wellbores={bores} wellboreId="wb-1" existingIds={['sv-old']} survey={editing} onAdded={(x) => added.push(x)} onClose={() => closed++} />,
    canEdit,
  )
  return { sent, added, closed: () => closed }
}

describe('SurveyDialog', () => {
  it('adds a survey and hands the new one back so its stations can be entered', async () => {
    const { sent, added } = setUp()
    const dialog = await screen.findByRole('dialog', { name: 'Add a survey' })
    await userEvent.selectOptions(within(dialog).getByLabelText('Wellbore'), 'wb-2')
    await userEvent.type(within(dialog).getByLabelText('Survey date'), '2025-03-14')
    await userEvent.selectOptions(within(dialog).getByLabelText('Type'), 'Gyro')
    await userEvent.type(within(dialog).getByLabelText('Company'), 'Ridgeline Directional')
    await userEvent.selectOptions(within(dialog).getByLabelText('Azimuths are from'), 'Grid north')
    await userEvent.type(within(dialog).getByLabelText('Vertical section azimuth (°)'), '355')
    await userEvent.click(within(dialog).getByRole('checkbox', { name: "This is the wellbore's definitive survey" }))
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(added.map((x) => x.id)).toEqual(['sv-new']))
    expect(sent).toEqual([
      {
        method: 'POST',
        path: '/api/app/well-detail/well-1/survey',
        body: {
          wellboreId: 'wb-2', surveyDate: '2025-03-14', type: 2, company: 'Ridgeline Directional', azimuthReference: 2,
          verticalSectionAzimuth: 355, isDefinitive: true, comments: null,
        },
      },
    ])
  })

  it('does not let a plan be the definitive survey', async () => {
    setUp()
    const dialog = await screen.findByRole('dialog')
    const definitive = within(dialog).getByRole('checkbox', { name: "This is the wellbore's definitive survey" })
    await userEvent.click(definitive)
    expect(definitive).toBeChecked()
    await userEvent.selectOptions(within(dialog).getByLabelText('Type'), 'Plan')
    expect(definitive).not.toBeChecked()
    expect(definitive).toBeDisabled()
    expect(within(dialog).getByText('A plan is kept for comparison and is never the path.')).toBeInTheDocument()
  })

  it('changes a header without touching which survey is definitive', async () => {
    const { sent, closed, added } = setUp(survey('sv-old', { type: 2, verticalSectionAzimuth: 12, comments: 'rerun' }))
    const dialog = await screen.findByRole('dialog', { name: 'Edit survey' })
    expect(within(dialog).getByLabelText('Survey date')).toHaveValue('2025-03-14')
    expect(within(dialog).getByLabelText('Vertical section azimuth (°)')).toHaveValue(12)
    // The wellbore and the definitive mark are not changed here.
    expect(within(dialog).queryByLabelText('Wellbore')).not.toBeInTheDocument()
    expect(within(dialog).queryByRole('checkbox')).not.toBeInTheDocument()

    await userEvent.clear(within(dialog).getByLabelText('Vertical section azimuth (°)'))
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(closed()).toBe(1))
    expect(sent[0]).toMatchObject({ method: 'PUT', path: '/api/app/well-detail/well-1/survey/sv-old', body: { type: 2, verticalSectionAzimuth: null, comments: 'rerun' } })
    expect(added).toEqual([])
  })
})
