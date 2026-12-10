import type { DrillingDayRow } from './api'
import { feet } from './format'

const width = 520
const height = 250
const left = 52
const right = 12
const top = 14
const bottom = 34

/** A round figure at or above the deepest point, for the foot of the depth axis. */
function axisFoot(deepest: number): number {
  const step = deepest <= 2000 ? 500 : deepest <= 10000 ? 2000 : 5000
  return Math.max(step, Math.ceil(deepest / step) * step)
}

/**
 * How deep the hole was at the end of each day, against days from spud, drawn as plain SVG with depth
 * downward. The proposed depth is a dashed line. Days with no depth entered are left out. What a
 * sighted reader takes from it is in its name.
 */
export function DepthChart({ days, proposedDepth }: { days: DrillingDayRow[]; proposedDepth: number | null }) {
  const known = days.filter((x): x is DrillingDayRow & { depth: number } => x.depth !== null)
  if (known.length === 0) {
    return <p className="text-sm text-slate-600">The chart is drawn once a day has a depth.</p>
  }

  const first = known[0]
  const last = known[known.length - 1]
  const lastDay = Math.max(1, ...known.map((x) => x.daysFromSpud))
  const firstDay = Math.min(0, ...known.map((x) => x.daysFromSpud))
  const foot = axisFoot(Math.max(proposedDepth ?? 0, ...known.map((x) => x.depth)))
  const x = (day: number) => left + ((day - firstDay) * (width - left - right)) / (lastDay - firstDay)
  const y = (depth: number) => top + (depth * (height - top - bottom)) / foot
  const gridStep = foot / 4
  const dayStep = Math.max(1, Math.ceil((lastDay - firstDay) / 12))
  const ticks: number[] = []
  for (let day = firstDay; day <= lastDay; day += dayStep) {
    ticks.push(day)
  }

  const name =
    `Depth against days from spud: ${known.length} ${known.length === 1 ? 'day' : 'days'}, ${feet(first.depth)} ft on day ${first.daysFromSpud} ` +
    `to ${feet(last.depth)} ft on day ${last.daysFromSpud}.` +
    (proposedDepth == null ? '' : ` Proposed depth ${feet(proposedDepth)} ft.`)

  return (
    <svg viewBox={`0 0 ${width} ${height}`} className="w-full max-w-2xl" role="img" aria-label={name}>
      {[0, 1, 2, 3, 4].map((i) => (
        <g key={i}>
          <line x1={left} x2={width - right} y1={y(i * gridStep)} y2={y(i * gridStep)} stroke="#e2e8f0" />
          <text x={left - 6} y={y(i * gridStep) + 4} fontSize="11" fill="#64748b" textAnchor="end">
            {feet(i * gridStep)}
          </text>
        </g>
      ))}
      {ticks.map((day) => (
        <text key={day} x={x(day)} y={height - 18} fontSize="11" fill="#64748b" textAnchor="middle">
          {day}
        </text>
      ))}
      <text x={(left + width - right) / 2} y={height - 3} fontSize="11" fill="#64748b" textAnchor="middle">
        Days from spud
      </text>
      {proposedDepth != null && (
        <>
          <line x1={left} x2={width - right} y1={y(proposedDepth)} y2={y(proposedDepth)} stroke="#b45309" strokeDasharray="5 4" />
          <text x={width - right - 2} y={y(proposedDepth) + 14} fontSize="11" fill="#b45309" textAnchor="end">
            Proposed depth {feet(proposedDepth)} ft
          </text>
        </>
      )}
      <polyline points={known.map((d) => `${x(d.daysFromSpud).toFixed(1)},${y(d.depth).toFixed(1)}`).join(' ')} fill="none" stroke="#1d4ed8" strokeWidth="2" />
      {known.map((d) => (
        <circle key={d.dayId} cx={x(d.daysFromSpud)} cy={y(d.depth)} r="3" fill="#1d4ed8" />
      ))}
    </svg>
  )
}
