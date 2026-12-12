import { dayNumber } from '@/components/charts/scale'
import { TimeChart, type ChartSeries } from '@/components/charts/TimeChart'
import { allocationStatus, type BatteryDay } from './api'
import { monthDays, monthLabel } from './month'

const products = [
  { key: 'oil', label: 'Oil, bbl', status: 'oilStatus' },
  { key: 'water', label: 'Water, bbl', status: 'waterStatus' },
  { key: 'gas', label: 'Gas, MCF', status: 'gasStatus' },
] as const

/** "oil and gas", "oil, water and gas" */
function listed(words: string[]): string {
  return words.length < 2 ? words.join('') : `${words.slice(0, -1).join(', ')} and ${words[words.length - 1]}`
}

const notShared = (day: BatteryDay) => products.filter((x) => day[x.status] !== allocationStatus.allocated).map((x) => x.key)

/**
 * What a battery made on each day of a month. The whole month is on the axis, so a month in
 * progress shows how far it has got. A day on which a product was not shared out among the wells
 * is shaded; the battery's own figure is still drawn. Nothing for a month with no days.
 */
export function BatteryMonthChart({ month, days }: { month: string; days: BatteryDay[] }) {
  if (days.length === 0) {
    return null
  }

  const all = monthDays(month)
  const series: ChartSeries[] = products.map((x) => ({ key: x.key, kind: x.key, label: x.label, points: days.map((day) => ({ date: day.date, value: day[x.key] })) }))

  // Days next to each other are shaded as one span.
  const shaded: { from: string; to: string }[] = []
  for (const day of days.filter((x) => notShared(x).length > 0)) {
    const last = shaded[shaded.length - 1]
    if (last && dayNumber(day.date) === dayNumber(last.to) + 1) {
      last.to = day.date
    } else {
      shaded.push({ from: day.date, to: day.date })
    }
  }

  const byDate = new Map(days.map((x) => [x.date, x]))
  return (
    <section aria-label="The month as a graph" className="rounded-xl border border-slate-200 bg-white p-4">
      <h2 className="mb-2 text-base font-semibold break-after-avoid">The month as a graph</h2>
      <TimeChart
        title={monthLabel(month)}
        from={all[0]}
        to={all[all.length - 1]}
        series={series}
        shaded={shaded}
        shadedLabel="Shaded: a day with a product not allocated"
        unit="per day"
        extra={{
          label: 'Allocation',
          of: (date) => {
            const missing = notShared(byDate.get(date)!)
            return missing.length === 0 ? 'allocated' : `${listed(missing)} not allocated`
          },
        }}
      />
    </section>
  )
}
