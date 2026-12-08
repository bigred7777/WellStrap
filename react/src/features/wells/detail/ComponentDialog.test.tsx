import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { answerLists, refusal } from '@/features/setup/testData'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { canEdit } from '../testData'
import { ComponentDialog } from './ComponentDialog'
import { wellDetail } from './testData'

const detail = wellDetail()
const casing = detail.wellbores[0].strings[1]
const tubing = detail.wellbores[0].completions[0].strings[1]
const liner = { ...casing, id: 'str-liner', kind: 2 as const, stringType: { id: 'sty-liner', name: 'Production liner', isActive: true } }

const options = (label: string) => within(screen.getByLabelText(label)).getAllByRole('option').map((x) => x.textContent)

describe('ComponentDialog', () => {
  it("offers only component types of the string's kind", async () => {
    answerLists()
    const view = renderWithProviders(<ComponentDialog wellId="well-1" string={tubing} onClose={() => {}} />, canEdit)
    await waitFor(() => expect(options('Component')).toEqual(['Tubing', 'Packer']))
    view.unmount()

    // A liner is built from casing parts.
    answerLists()
    renderWithProviders(<ComponentDialog wellId="well-1" string={liner} onClose={() => {}} />, canEdit)
    await waitFor(() => expect(options('Component')).toEqual(['Casing', 'Float shoe']))
  })

  it('requires type, quantity and length, and leaves diameters optional', async () => {
    answerLists()
    const posted: unknown[] = []
    server.use(
      http.post('*/api/app/well-detail/well-1/component/str-tbg', async ({ request }) => {
        posted.push(await request.json())
        return HttpResponse.json(detail)
      }),
    )
    let closed = false
    renderWithProviders(<ComponentDialog wellId="well-1" string={tubing} onClose={() => (closed = true)} />, canEdit)

    await waitFor(() => expect(options('Component')).toEqual(['Tubing', 'Packer']))
    for (const label of ['Component', 'Quantity', 'Total length (ft)']) {
      expect(screen.getByLabelText(label)).toBeRequired()
    }
    for (const label of ['Outside diameter (in)', 'Inside diameter (in)', 'Weight (lb/ft)', 'Grade']) {
      expect(screen.getByLabelText(label)).not.toBeRequired()
    }
    expect(screen.getByLabelText('Quantity')).toHaveValue(1)

    await userEvent.selectOptions(screen.getByLabelText('Component'), 'Packer')
    await userEvent.type(screen.getByLabelText('Total length (ft)'), '7.2')
    await userEvent.type(screen.getByLabelText('Manufacturer'), ' Baker ')
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(closed).toBe(true))

    expect(posted).toEqual([
      {
        componentTypeId: 'ct-packer', quantity: 1, length: 7.2, outsideDiameter: null, insideDiameter: null, weight: null,
        grade: null, connection: null, coating: null, manufacturer: 'Baker', model: null, serialNumber: null, comments: null,
      },
    ])
  })

  it('edits a component in place, keeping its values', async () => {
    answerLists()
    const put: { url: string; body: unknown }[] = []
    server.use(
      http.put('*/api/app/well-detail/well-1/component', async ({ request }) => {
        put.push({ url: new URL(request.url).search, body: await request.json() })
        return HttpResponse.json(detail)
      }),
    )
    renderWithProviders(
      <ComponentDialog wellId="well-1" string={tubing} component={tubing.components[0]} onClose={() => {}} />,
      canEdit,
    )

    expect(await screen.findByRole('heading', { name: 'Edit tubing' })).toBeInTheDocument()
    expect(screen.getByLabelText('Total length (ft)')).toHaveValue(8100)
    expect(screen.getByLabelText('Inside diameter (in)')).toHaveValue(2.441)
    await waitFor(() => expect(screen.getByLabelText('Component')).toHaveValue('ct-tubing'))
    await userEvent.clear(screen.getByLabelText('Quantity'))
    await userEvent.type(screen.getByLabelText('Quantity'), '262')
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(put).toHaveLength(1))

    expect(put[0].url).toBe('?stringId=str-tbg&componentId=c-tbg-1')
    expect(put[0].body).toMatchObject({ componentTypeId: 'ct-tubing', quantity: 262, length: 8100, outsideDiameter: 2.875, grade: 'J-55' })
  })

  it('shows the inside-diameter refusal beside that field', async () => {
    answerLists()
    server.use(
      http.post('*/api/app/well-detail/well-1/component/str-tbg', () =>
        refusal('WellStrap:Strings:InsideDiameterNotSmaller', 'The inside diameter must be smaller than the outside diameter.'),
      ),
    )
    renderWithProviders(<ComponentDialog wellId="well-1" string={tubing} onClose={() => {}} />, canEdit)

    await waitFor(() => expect(options('Component')).toEqual(['Tubing', 'Packer']))
    await userEvent.type(screen.getByLabelText('Total length (ft)'), '31')
    await userEvent.type(screen.getByLabelText('Outside diameter (in)'), '2.875')
    await userEvent.type(screen.getByLabelText('Inside diameter (in)'), '3')
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    const alert = await screen.findByRole('alert')
    expect(alert).toHaveTextContent('The inside diameter must be smaller than the outside diameter.')
    expect(screen.getByLabelText('Inside diameter (in)').parentElement).toContainElement(alert)
    expect(screen.getAllByRole('alert')).toHaveLength(1)
  })
})
