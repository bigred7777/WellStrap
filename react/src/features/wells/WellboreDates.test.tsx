import { screen, within } from '@testing-library/react'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { answerWellDetail, wellDetailWith } from './detail/testData'
import { completion, entry, overview, viewOnly, wellbore } from './testData'
import { formToWellbore, wellboreToForm } from './WellFormFields'
import { WellOverviewPage } from './WellOverviewPage'

describe("A wellbore's drilling dates", () => {
  it('are shown on the Overview when they have been entered', async () => {
    const bores = [wellbore(1, [completion(1, [entry('as-1', '2024-01-01')])], { spudDate: '2026-03-02', totalDepthDate: '2026-03-10', proposedDepth: 8400 })]
    answerWellDetail(wellDetailWith(() => undefined))
    server.use(http.get('*/api/app/wells/well-1', () => HttpResponse.json(overview({ wellbores: bores }))))
    renderWithProviders(<WellOverviewPage />, { ...viewOnly, route: '/wells/well-1' })

    const spud = await screen.findByText('Spud date')
    expect(spud.nextElementSibling).toHaveTextContent('Mar 2, 2026')
    const facts = within(spud.closest('dl')!)
    expect(facts.getByText('Reached TD on').nextElementSibling).toHaveTextContent('Mar 10, 2026')
    expect(facts.getByText('Proposed depth').nextElementSibling).toHaveTextContent('8,400 ft')
  })

  it('go through the wellbore form and back, empty ones as nothing', () => {
    const sent = formToWellbore(wellboreToForm({ spudDate: '2026-03-02', totalDepthDate: null, proposedDepth: 8400 }))
    expect([sent.spudDate, sent.totalDepthDate, sent.proposedDepth]).toEqual(['2026-03-02', null, 8400])
    const blank = formToWellbore(wellboreToForm())
    expect([blank.spudDate, blank.totalDepthDate, blank.proposedDepth]).toEqual([null, null, null])
  })
})
