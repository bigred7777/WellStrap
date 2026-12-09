import type { PathPoint } from './api'

const width = 520
const height = 360
const left = 52
const right = 12
const top = 12
const bottom = 34

interface Extents {
  minX: number
  maxX: number
  minY: number
  maxY: number
}

/**
 * Fits a plot into the room it has with one scale for both directions, so that depth and distance
 * are drawn alike and an angle on the page is the angle in the ground.
 */
export function plotScale(extents: Extents, plotWidth: number, plotHeight: number) {
  const spanX = Math.max(extents.maxX - extents.minX, 1)
  const spanY = Math.max(extents.maxY - extents.minY, 1)
  const scale = Math.min((plotWidth - left - right) / spanX, (plotHeight - top - bottom) / spanY)
  return {
    scale,
    x: (value: number) => left + (value - extents.minX) * scale,
    y: (value: number) => top + (value - extents.minY) * scale,
  }
}

/** A round step for an axis: about five ticks across the span. */
function step(span: number): number {
  const rough = Math.max(span, 1) / 5
  const power = 10 ** Math.floor(Math.log10(rough))
  const lead = rough / power
  return (lead >= 5 ? 5 : lead >= 2 ? 2 : 1) * power
}

function ticks(min: number, max: number, size: number): number[] {
  const marks: number[] = []
  for (let value = Math.ceil(min / size) * size; value <= max + 1e-9; value += size) {
    // Zero is zero, not the "-0" that rounding a small negative leaves.
    marks.push(Math.round(value) || 0)
  }

  return marks
}

interface Props {
  /** Section: true vertical depth downward against vertical section. Plan: north upward against east. */
  kind: 'section' | 'plan'
  points: PathPoint[]
  planPoints?: PathPoint[] | null
  parentPoints?: PathPoint[] | null
  /** The plot's name and text alternative. */
  label: string
}

const whole = new Intl.NumberFormat('en-US', { maximumFractionDigits: 0 })

/** A survey's path as a line, with the wellbore's plan dashed and a sidetrack's parent in grey behind it. */
export function PathPlot({ kind, points, planPoints, parentPoints, label }: Props) {
  // The horizontal and vertical value of a point. In the plan view north is up, so it is drawn negated.
  const of = (point: PathPoint): [number, number] | null =>
    kind === 'section'
      ? point.verticalSection === null
        ? null
        : [point.verticalSection, point.tvd]
      : point.east === null || point.north === null
        ? null
        : [point.east, -point.north]

  const placed = (list: PathPoint[] | null | undefined) =>
    (list ?? []).map((x) => ({ at: of(x), projected: x.isProjected })).filter((x): x is { at: [number, number]; projected: boolean } => x.at !== null)
  const survey = placed(points)
  if (survey.length === 0) {
    return null
  }

  const plan = placed(planPoints)
  const parent = placed(parentPoints)
  const all = [...survey, ...plan, ...parent].map((x) => x.at)
  const extents = {
    minX: Math.min(0, ...all.map((x) => x[0])),
    maxX: Math.max(0, ...all.map((x) => x[0])),
    minY: Math.min(0, ...all.map((x) => x[1])),
    maxY: Math.max(0, ...all.map((x) => x[1])),
  }
  const { x, y } = plotScale(extents, width, height)
  const line = (list: { at: [number, number] }[]) => list.map((p) => `${x(p.at[0]).toFixed(1)},${y(p.at[1]).toFixed(1)}`).join(' ')

  const surveyed = survey.filter((p) => !p.projected)
  // The projection starts where the survey stops.
  const projected = survey.some((p) => p.projected) ? [...surveyed.slice(-1), ...survey.filter((p) => p.projected)] : []
  const floor = y(extents.maxY)
  // Both directions are to one scale, so they are marked at one step: the longer one's.
  const size = step(Math.max(extents.maxX - extents.minX, extents.maxY - extents.minY))

  return (
    <svg viewBox={`0 0 ${width} ${height}`} role="img" aria-label={label} className="h-auto w-full">
      {ticks(extents.minY, extents.maxY, size).map((value) => (
        <g key={`y${value}`}>
          <line x1={left} x2={width - right} y1={y(value)} y2={y(value)} stroke="#e2e8f0" />
          <text x={left - 6} y={y(value) + 4} fontSize="10" textAnchor="end" fill="#64748b">
            {whole.format(kind === 'section' || value === 0 ? value : -value)}
          </text>
        </g>
      ))}
      {ticks(extents.minX, extents.maxX, size).map((value) => (
        <g key={`x${value}`}>
          <line x1={x(value)} x2={x(value)} y1={top} y2={floor} stroke="#e2e8f0" />
          <text x={x(value)} y={floor + 14} fontSize="10" textAnchor="middle" fill="#64748b">
            {whole.format(value)}
          </text>
        </g>
      ))}
      {parent.length > 1 && <polyline data-path="parent" fill="none" stroke="#cbd5e1" strokeWidth="2" points={line(parent)} />}
      {plan.length > 1 && <polyline data-path="plan" fill="none" stroke="#64748b" strokeWidth="1.5" strokeDasharray="5 4" points={line(plan)} />}
      <polyline data-path="survey" fill="none" stroke="#0f766e" strokeWidth="2" points={line(surveyed)} />
      {projected.length > 1 && <polyline data-path="projected" fill="none" stroke="#b45309" strokeWidth="2" strokeDasharray="3 3" points={line(projected)} />}
      {kind === 'plan' && (
        <g data-wellhead>
          <circle cx={x(0)} cy={y(0)} r="4" fill="#0f172a" />
          <text x={x(0) + 8} y={y(0) - 6} fontSize="10" fill="#0f172a">
            wellhead
          </text>
        </g>
      )}
      <text x={(left + width - right) / 2} y={height - 4} fontSize="10" textAnchor="middle" fill="#475569">
        {kind === 'section' ? 'Vertical section (ft)' : 'East (ft)'}
      </text>
      <text x={12} y={(top + floor) / 2} fontSize="10" textAnchor="middle" fill="#475569" transform={`rotate(-90 12 ${(top + floor) / 2})`}>
        {kind === 'section' ? 'TVD (ft)' : 'North (ft)'}
      </text>
    </svg>
  )
}
