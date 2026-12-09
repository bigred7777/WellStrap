import { barrels, dayText, plain } from '@/features/gauging/format'
import type { WellVolumes } from '@/features/production/api'
import { productUnits, type Product } from '@/features/production/status'

const width = 900
const height = 190
const left = 44
const right = 10
const top = 14
const bottom = 30

/** One figure per day, completions added together; null when any of them was not allocated that day. */
export function dailyTotals(rows: WellVolumes[], product: Product): { date: string; value: number | null }[] {
  const days = new Map<string, number | null>()
  for (const row of rows) {
    const value = row[product]
    const sofar = days.get(row.date)
    days.set(row.date, value === null || sofar === null ? null : Math.round(((sofar ?? 0) + value) * 100) / 100)
  }

  return [...days.entries()].sort((a, b) => a[0].localeCompare(b[0])).map(([date, value]) => ({ date, value }))
}

/**
 * The well's allocated volume per day as a line, drawn as plain SVG. Days that were not allocated
 * break the line and are shaded. The figures a sighted reader takes from it are in its name.
 */
export function ProductionChart({ rows, product }: { rows: WellVolumes[]; product: Product }) {
  const days = dailyTotals(rows, product)
  const known = days.filter((x): x is { date: string; value: number } => x.value !== null)
  if (days.length === 0 || known.length === 0) {
    return null
  }

  const unit = productUnits[product]
  const amount = (value: number) => `${product === 'gas' ? plain(value) : barrels(value)} ${unit}`
  const highest = known.reduce((best, x) => (x.value > best.value ? x : best))
  const lowest = Math.min(0, ...known.map((x) => x.value))
  const ceiling = Math.max(highest.value, lowest + 1)
  const last = known[known.length - 1]
  const missing = days.length - known.length

  const x = (index: number) => left + (days.length === 1 ? 0 : (index * (width - left - right)) / (days.length - 1))
  const y = (value: number) => top + ((ceiling - value) * (height - top - bottom)) / (ceiling - lowest)
  const step = days.length === 1 ? width - left - right : (width - left - right) / (days.length - 1)

  // The line is broken wherever a day has no figure.
  const segments: string[][] = [[]]
  days.forEach((day, index) => {
    if (day.value === null) {
      segments.push([])
    } else {
      segments[segments.length - 1].push(`${x(index).toFixed(1)},${y(day.value).toFixed(1)}`)
    }
  })

  const name =
    `Allocated ${product} per day, ${dayText(days[0].date)} to ${dayText(days[days.length - 1].date)}. ` +
    `Highest ${amount(highest.value)} on ${dayText(highest.date)}. ${dayText(last.date)}: ${amount(last.value)}.` +
    (missing > 0 ? ` ${missing} ${missing === 1 ? 'day' : 'days'} not allocated.` : '')

  return (
    <svg viewBox={`0 0 ${width} ${height}`} role="img" aria-label={name} className="h-48 w-full">
      {[lowest, (lowest + ceiling) / 2, ceiling].map((tick) => (
        <g key={tick}>
          <line x1={left} x2={width - right} y1={y(tick)} y2={y(tick)} stroke={tick === lowest ? '#cbd5e1' : '#e2e8f0'} />
          <text x={left - 6} y={y(tick) + 4} fontSize="11" textAnchor="end" fill="#64748b">
            {product === 'gas' ? plain(Math.round(tick)) : plain(Math.round(tick * 10) / 10)}
          </text>
        </g>
      ))}
      {days.map((day, index) =>
        day.value === null ? (
          <rect key={day.date} data-gap x={x(index) - step / 2} y={top} width={step} height={height - top - bottom} fill="#fef3c7">
            <title>{`${dayText(day.date)}: not allocated`}</title>
          </rect>
        ) : null,
      )}
      {segments.filter((points) => points.length > 1).map((points) => (
        <polyline key={points[0]} fill="none" stroke="#0f766e" strokeWidth="2" points={points.join(' ')} />
      ))}
      {days.map((day, index) =>
        day.value === null ? null : (
          <circle key={day.date} data-point cx={x(index)} cy={y(day.value)} r={days.length > 45 ? 1.5 : 3} fill={day.value < 0 ? '#b91c1c' : '#0f766e'}>
            <title>{`${dayText(day.date)}: ${amount(day.value)}`}</title>
          </circle>
        ),
      )}
      <text x={left} y={height - 8} fontSize="11" fill="#64748b">
        {dayText(days[0].date)}
      </text>
      <text x={width - right} y={height - 8} fontSize="11" textAnchor="end" fill="#64748b">
        {dayText(days[days.length - 1].date)}
      </text>
    </svg>
  )
}
