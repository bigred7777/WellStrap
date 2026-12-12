import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { useState } from 'react'
import { describe, expect, it } from 'vitest'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { SetupLayout } from './SetupLayout'
import { refusal, setupGranted, timeZone, zoneChoices } from './testData'
import { TimeZonePage } from './TimeZonePage'
import { ZoneField } from './ZoneField'

function answer(current: object = timeZone()) {
  const sent: unknown[] = []
  server.use(
    http.get('*/api/app/time-zone', () => HttpResponse.json(current)),
    http.get('*/api/app/time-zone/choices', () => HttpResponse.json(zoneChoices)),
    http.put('*/api/app/time-zone', async ({ request }) => {
      const body = (await request.json()) as { zone: string }
      sent.push(body)
      return body.zone === 'America/Edmonton'
        ? refusal('WellStrap:TimeZone:Unknown', '"America/Edmonton" is not a time zone the server knows.')
        : HttpResponse.json(timeZone({ zone: body.zone, display: 'Mountain (Denver)', now: '2026-12-11T20:12:00', shortName: 'MST' }))
    }),
  )
  return sent
}

describe('TimeZonePage', () => {
  it('shows the zone, the time there now and today', async () => {
    answer()
    renderWithProviders(<TimeZonePage />, setupGranted)

    expect(await screen.findByText('Central (Chicago)')).toBeInTheDocument()
    expect(screen.getByText('Friday, December 11, 2026, 9:12 PM CST')).toBeInTheDocument()
    expect(screen.getByText('December 11, 2026')).toBeInTheDocument()
    expect(screen.queryByText(/not set/)).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Change' })).toBeInTheDocument()
  })

  it('says when none is set and the server\'s is used', async () => {
    answer(timeZone({ zone: 'UTC', display: 'UTC', isSet: false, now: '2026-12-12T03:12:00', today: '2026-12-12', shortName: 'UTC' }))
    renderWithProviders(<TimeZonePage />, setupGranted)

    expect(await screen.findByText("not set: using the server's")).toBeInTheDocument()
    expect(screen.getByText('Saturday, December 12, 2026, 3:12 AM UTC')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Set the time zone' })).toBeInTheDocument()
  })

  it('changes the zone after saying what that does and does not do', async () => {
    const sent = answer()
    renderWithProviders(<TimeZonePage />, setupGranted)

    await userEvent.click(await screen.findByRole('button', { name: 'Change' }))
    const dialog = await screen.findByRole('dialog', { name: 'Change the time zone' })
    expect(within(dialog).getByRole('note')).toHaveTextContent(
      'Dates and times already entered keep their values. A well marked down at 6:30 AM stays at 6:30 AM. What changes is which moment counts as "now" and which day counts as "today".',
    )
    const field = await within(dialog).findByLabelText('Time zone')
    await waitFor(() => expect(field).toHaveValue('America/Chicago'))
    await userEvent.selectOptions(field, 'America/Denver')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(sent).toEqual([{ zone: 'America/Denver' }])
    expect(await screen.findByText('Mountain (Denver)')).toBeInTheDocument()
    expect(screen.getByText('Friday, December 11, 2026, 8:12 PM MST')).toBeInTheDocument()
  })

  it('shows a refusal in words and keeps the dialog open', async () => {
    answer()
    renderWithProviders(<TimeZonePage />, setupGranted)

    await userEvent.click(await screen.findByRole('button', { name: 'Change' }))
    const dialog = await screen.findByRole('dialog')
    await userEvent.selectOptions(await within(dialog).findByLabelText('Time zone'), 'Other…')
    await userEvent.selectOptions(within(dialog).getByLabelText('Zone'), 'America/Edmonton')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }))

    expect(await within(dialog).findByText('"America/Edmonton" is not a time zone the server knows.')).toBeInTheDocument()
    expect(screen.getByRole('dialog')).toBeInTheDocument()
  })

  it('is reached from the setup links', async () => {
    renderWithProviders(<SetupLayout />, { ...setupGranted, route: '/setup/operators' })
    expect(await screen.findByRole('link', { name: 'Time zone' })).toHaveAttribute('href', '/setup/time-zone')
  })
})

describe('ZoneField', () => {
  function Held({ start }: { start: string }) {
    const [value, setValue] = useState(start)
    return (
      <>
        <ZoneField id="z" value={value} onChange={setValue} choices={zoneChoices} hint="Whose clock." />
        <output>{value}</output>
      </>
    )
  }

  it('offers the usual zones by name, then Other', () => {
    render(<Held start="America/Chicago" />)
    const field = screen.getByLabelText('Time zone')
    expect(within(field).getAllByRole('option').map((x) => x.textContent)).toEqual([
      'Eastern (New York)', 'Central (Chicago)', 'Mountain (Denver)', 'Mountain, no daylight saving (Phoenix)', 'Pacific (Los Angeles)',
      'Alaska (Anchorage)', 'Hawaii (Honolulu)', 'Other…',
    ])
    expect(field).toHaveValue('America/Chicago')
    expect(field).toHaveAccessibleDescription('Whose clock.')
    expect(screen.queryByLabelText('Zone')).not.toBeInTheDocument()
  })

  it('opens every zone under Other', async () => {
    render(<Held start="America/Chicago" />)
    await userEvent.selectOptions(screen.getByLabelText('Time zone'), 'Other…')

    const all = screen.getByLabelText('Zone')
    expect(within(all).getAllByRole('option').map((x) => x.textContent)).toEqual(zoneChoices.all)
    // It lands on the first zone that is not one of the usual.
    expect(screen.getByRole('status')).toHaveTextContent('America/Edmonton')
    await userEvent.selectOptions(all, 'Pacific/Auckland')
    expect(screen.getByRole('status')).toHaveTextContent('Pacific/Auckland')

    await userEvent.selectOptions(screen.getByLabelText('Time zone'), 'America/Denver')
    expect(screen.getByRole('status')).toHaveTextContent('America/Denver')
    expect(screen.queryByLabelText('Zone')).not.toBeInTheDocument()
  })

  it('opens on Other for a zone that is not a usual one, and keeps one the list lacks', () => {
    const first = render(<Held start="America/Halifax" />)
    expect(screen.getByLabelText('Time zone')).toHaveValue('__other__')
    expect(screen.getByLabelText('Zone')).toHaveValue('America/Halifax')
    first.unmount()

    render(<Held start="Asia/Kolkata" />)
    expect(screen.getByLabelText('Zone')).toHaveValue('Asia/Kolkata')
  })
})
