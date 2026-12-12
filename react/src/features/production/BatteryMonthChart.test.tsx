import { render, screen, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { BatteryMonthChart } from './BatteryMonthChart'
import { batteryDay } from './testData'

const ten = Array.from({ length: 10 }, (_, index) => batteryDay(`2026-12-${String(index + 1).padStart(2, '0')}`, { oil: 40 + index }))
const marks = (container: HTMLElement, key: string) => container.querySelectorAll(`[data-series="${key}"] [data-mark]`)

describe('BatteryMonthChart', () => {
  it('draws each day of oil, water and gas across the whole month', () => {
    const { container } = render(<BatteryMonthChart month="2026-12" days={ten} />)

    const section = screen.getByRole('region', { name: 'The month as a graph' })
    // The range runs to the end of the month, so the eye sees how far the month has got.
    expect(within(section).getByRole('img')).toHaveAccessibleName(/^December 2026, Dec 1, 2026 to Dec 31, 2026\. Oil, bbl: latest 49 on Dec 10, 2026, highest 49 on Dec 10, 2026\./)
    for (const key of ['oil', 'water', 'gas']) {
      expect(marks(container, key)).toHaveLength(10)
    }
    expect(within(section).getAllByRole('checkbox').map((x) => x.getAttribute('aria-label'))).toEqual(['Show Oil, bbl', 'Show Water, bbl', 'Show Gas, MCF'])
    expect(container.querySelectorAll('[data-shaded]')).toHaveLength(0)
    expect(screen.queryByText(/Shaded/)).not.toBeInTheDocument()
  })

  it('has no choice of scale or range', () => {
    render(<BatteryMonthChart month="2026-12" days={ten} />)
    expect(screen.queryByRole('group')).not.toBeInTheDocument()
  })

  it('shades a day with a product not allocated and names the product in its figures', () => {
    const days = [...ten]
    days[2] = batteryDay('2026-12-03', { oilStatus: 3 })
    days[5] = batteryDay('2026-12-06', { oilStatus: 3, waterStatus: 3, gasStatus: 2 })
    const { container } = render(<BatteryMonthChart month="2026-12" days={days} />)

    expect(container.querySelectorAll('[data-shaded]')).toHaveLength(2)
    expect(screen.getByText('Shaded: a day with a product not allocated')).toBeInTheDocument()
    const rows = within(screen.getByRole('table')).getAllByRole('row')
    expect(within(rows[0]).getAllByRole('columnheader').map((x) => x.textContent)).toEqual(['Date', 'Oil, bbl', 'Water, bbl', 'Gas, MCF', 'Allocation'])
    expect(within(rows[1]).getAllByRole('cell')[3]).toHaveTextContent('allocated')
    expect(within(rows[3]).getAllByRole('cell')[3]).toHaveTextContent('oil not allocated')
    expect(within(rows[6]).getAllByRole('cell')[3]).toHaveTextContent('oil, water and gas not allocated')
    // The battery's own figure is still drawn on such a day: it is the sharing out that is missing.
    expect(marks(container, 'oil')).toHaveLength(10)
  })

  it('shades neighbouring days as one span', () => {
    const days = [...ten]
    days[2] = batteryDay('2026-12-03', { oilStatus: 3 })
    days[3] = batteryDay('2026-12-04', { oilStatus: 3 })
    const { container } = render(<BatteryMonthChart month="2026-12" days={days} />)
    expect(container.querySelectorAll('[data-shaded]')).toHaveLength(1)
  })

  it('is not there without days', () => {
    const { container } = render(<BatteryMonthChart month="2026-12" days={[]} />)
    expect(container).toBeEmptyDOMElement()
  })

  it('knows how long February is', () => {
    render(<BatteryMonthChart month="2028-02" days={[batteryDay('2028-02-01'), batteryDay('2028-02-02')]} />)
    expect(screen.getByRole('img')).toHaveAccessibleName(/Feb 1, 2028 to Feb 29, 2028/)
  })
})
