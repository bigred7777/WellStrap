import { useState } from 'react'
import { FiguresTable } from './FiguresTable'
import { dayNumber, linearScale, logScale, timeScale } from './scale'

export type SeriesKind = 'oil' | 'water' | 'gas' | 'level'

/** A value of null is a gap. An open mark and a note say the point is not like the others. */
export type ChartPoint = { date: string; value: number | null; open?: boolean; note?: string; mark?: string }

/** A series that is not joined is drawn as separate open marks. */
export type ChartSeries = { key: string; kind: SeriesKind; label: string; points: ChartPoint[]; joined?: boolean }

/** A level held over spans of days, drawn as a thin stepped line: a target. */
export type ChartStep = { key: string; kind: SeriesKind; label: string; spans: { from: string; to: string; value: number }[] }

export type ChartProps = {
  title: string
  from: string
  to: string
  series: ChartSeries[]
  steps?: ChartStep[]
  shaded?: { from: string; to: string }[]
  shadedLabel?: string
  scale?: 'linear' | 'log'
  /** Larger values lower on the page, and zero not forced into range. */
  depth?: boolean
  unit: string
  notes?: string[]
  dateLabel?: (date: string) => string
  valueLabel?: (value: number) => string
  /** A further column of the figures table. */
  extra?: { label: string; of(date: string): string }
}

const width = 900
const height = 260
/** The drawing area inside the axes, in the units of the picture. */
export const plot = { left: 52, right: width - 14, top: 22, bottom: height - 30 }

const look: Record<SeriesKind, { colour: string; dash?: string }> = {
  oil: { colour: '#15803d' },
  water: { colour: '#1d4ed8', dash: '6 4' },
  gas: { colour: '#b91c1c', dash: '2 4' },
  level: { colour: '#1d4ed8', dash: '6 4' },
}

const months = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec']

/** "Dec 3, 2026" */
export function shortDate(date: string): string {
  const [year, month, day] = date.split('-').map(Number)
  return `${months[month - 1]} ${day}, ${year}`
}

/** "Dec 2026" */
export function monthText(date: string): string {
  const [year, month] = date.split('-').map(Number)
  return `${months[month - 1]} ${year}`
}

/** Up to two decimals, with thousands separated. */
export function figure(value: number): string {
  return value.toLocaleString('en-US', { maximumFractionDigits: 2 })
}

const round = (value: number) => Math.round(value * 10) / 10

function Mark({ kind, x, y, open, title }: { kind: SeriesKind; x: number; y: number; open: boolean; title: string }) {
  const colour = look[kind].colour
  const shared = { 'data-mark': true, 'data-open': open ? true : undefined, 'data-y': y, fill: open ? '#ffffff' : colour, stroke: colour, strokeWidth: 1.5 }
  const tip = <title>{title}</title>
  if (kind === 'oil') {
    return <circle {...shared} cx={x} cy={y} r={3}>{tip}</circle>
  }

  if (kind === 'gas') {
    return <path {...shared} d={`M${x} ${round(y - 4)} L${round(x + 4)} ${round(y + 3)} L${round(x - 4)} ${round(y + 3)} Z`}>{tip}</path>
  }

  return <rect {...shared} x={round(x - 3)} y={round(y - 3)} width={6} height={6}>{tip}</rect>
}

function Swatch({ kind, open, thin }: { kind: SeriesKind; open?: boolean; thin?: boolean }) {
  const { colour, dash } = look[kind]
  return (
    <svg width={open ? 14 : 34} height="10" aria-hidden="true" className="shrink-0">
      {!open && <line x1="0" x2="34" y1="5" y2="5" stroke={colour} strokeWidth={thin ? 1 : 2} strokeDasharray={thin ? undefined : dash} strokeOpacity={thin ? 0.6 : 1} />}
      {open &&
        (kind === 'oil' ? (
          <circle cx="7" cy="5" r="3.5" fill="#fff" stroke={colour} strokeWidth="1.5" />
        ) : kind === 'gas' ? (
          <path d="M7 1 L11 8 L3 8 Z" fill="#fff" stroke={colour} strokeWidth="1.5" />
        ) : (
          <rect x="4" y="2" width="6" height="6" fill="#fff" stroke={colour} strokeWidth="1.5" />
        ))}
    </svg>
  )
}

/**
 * Dated series on one pair of axes, as plain SVG. A missing value breaks the line. Each kind
 * has its own colour, dash and mark, so the picture reads without colour. The figures are in a
 * table that screen readers and paper get.
 */
export function TimeChart(props: ChartProps) {
  const { title, from, to, steps = [], shaded = [], scale: kind = 'linear', depth = false, unit, notes = [] } = props
  const dateLabel = props.dateLabel ?? shortDate
  const valueLabel = props.valueLabel ?? figure
  const [off, setOff] = useState<string[]>([])
  const shown = props.series.filter((x) => !off.includes(x.key))
  const shownSteps = steps.filter((x) => shown.some((s) => s.kind === x.kind))

  const values = [
    ...shown.flatMap((x) => x.points.map((p) => p.value).filter((v): v is number => v !== null)),
    ...shownSteps.flatMap((x) => x.spans.map((s) => s.value)),
  ]
  const yScale = kind === 'log' ? logScale(values) : linearScale(values, { includeZero: !depth })
  const xScale = timeScale(from, to)
  const x = (date: string) => round(plot.left + Math.min(1, Math.max(0, xScale.at(date))) * (plot.right - plot.left))
  const y = (value: number) => {
    const part = yScale.at(value)
    return round(depth ? plot.top + part * (plot.bottom - plot.top) : plot.bottom - part * (plot.bottom - plot.top))
  }
  const dayWidth = dayNumber(to) === dayNumber(from) ? plot.right - plot.left : (plot.right - plot.left) / (dayNumber(to) - dayNumber(from))
  const zeroOnLog = kind === 'log' && shown.some((s) => s.points.some((p) => p.value !== null && p.value <= 0))

  const name =
    `${title}, ${dateLabel(from)} to ${dateLabel(to)}. ` +
    shown
      .map((s) => {
        const known = s.points.filter((p): p is ChartPoint & { value: number } => p.value !== null)
        if (known.length === 0) {
          return `${s.label}: no figures.`
        }

        const latest = known[known.length - 1]
        const best = known.reduce((a, b) => (b.value > a.value ? b : a))
        return `${s.label}: latest ${valueLabel(latest.value)} on ${dateLabel(latest.date)}, ${depth ? 'deepest' : 'highest'} ${valueLabel(best.value)} on ${dateLabel(best.date)}.`
      })
      .join(' ')

  return (
    <figure className="m-0">
      {/* The picture and its legend stay on one sheet of paper; the table of figures may run on. */}
      <div data-drawing className="break-inside-avoid">
        {/* On a narrow screen the picture keeps a readable width and scrolls sideways. */}
        <div className="overflow-x-auto print:overflow-visible">
          <svg viewBox={`0 0 ${width} ${height}`} role="img" aria-label={name} className="block h-auto w-full min-w-[640px] print:min-w-0 print:grayscale">
            <text x={plot.left} y={plot.top - 9} fontSize="11" fill="#64748b">
              {unit}
              {kind === 'log' ? ', log scale' : ''}
            </text>
            {shaded.map((span) => (
              <rect
                key={span.from}
                data-shaded
                x={round(Math.max(plot.left, x(span.from) - dayWidth / 2))}
                y={plot.top}
                width={round(Math.min(plot.right, x(span.to) + dayWidth / 2) - Math.max(plot.left, x(span.from) - dayWidth / 2))}
                height={plot.bottom - plot.top}
                fill="#fef3c7"
              />
            ))}
            {yScale.minor.map((tick) => (
              <g key={`minor-${tick}`}>
                <line x1={plot.left} x2={plot.right} y1={y(tick)} y2={y(tick)} stroke="#f1f5f9" />
                <text x={plot.left - 6} y={y(tick) + 4} fontSize="10" textAnchor="end" fill="#94a3b8">{valueLabel(tick)}</text>
              </g>
            ))}
            {yScale.ticks.map((tick) => (
              <g key={tick}>
                <line x1={plot.left} x2={plot.right} y1={y(tick)} y2={y(tick)} stroke="#e2e8f0" />
                <text x={plot.left - 6} y={y(tick) + 4} fontSize="11" textAnchor="end" fill="#64748b">{valueLabel(tick)}</text>
              </g>
            ))}
            {xScale.ticks.map((tick) => (
              <g key={tick.date}>
                <line x1={x(tick.date)} x2={x(tick.date)} y1={plot.bottom} y2={plot.bottom + 4} stroke="#94a3b8" />
                <text x={x(tick.date)} y={plot.bottom + 17} fontSize="11" textAnchor="middle" fill="#64748b">{tick.label}</text>
              </g>
            ))}
            <line x1={plot.left} x2={plot.right} y1={plot.bottom} y2={plot.bottom} stroke="#94a3b8" />
            <line x1={plot.left} x2={plot.left} y1={plot.top} y2={plot.bottom} stroke="#94a3b8" />

            {shownSteps.map((step) => (
              <g key={step.key}>
                {step.spans.map((span) => (
                  <line
                    key={span.from}
                    data-step
                    x1={x(span.from < from ? from : span.from)}
                    x2={x(span.to > to ? to : span.to)}
                    y1={y(span.value)}
                    y2={y(span.value)}
                    stroke={look[step.kind].colour}
                    strokeOpacity="0.6"
                  >
                    <title>{`${step.label}: ${valueLabel(span.value)}`}</title>
                  </line>
                ))}
              </g>
            ))}

            {shown.map((s) => {
              const joined = s.joined ?? true
              const runs: ChartPoint[][] = [[]]
              for (const point of s.points) {
                if (point.value === null) {
                  runs.push([])
                } else {
                  runs[runs.length - 1].push(point)
                }
              }

              const known = runs.flat()
              const everyMark = !joined || known.length <= 60
              const lone = new Set(runs.filter((run) => run.length === 1).map((run) => run[0].date))
              return (
                <g key={s.key} data-series={s.key}>
                  {joined &&
                    runs
                      .filter((run) => run.length > 1)
                      .map((run) => (
                        <path
                          key={run[0].date}
                          data-segment
                          d={`M${run.map((p) => `${x(p.date)} ${y(p.value!)}`).join(' L')}`}
                          fill="none"
                          stroke={look[s.kind].colour}
                          strokeWidth="1.8"
                          strokeDasharray={look[s.kind].dash}
                        />
                      ))}
                  {known.map((p) => {
                    const atZero = kind === 'log' && p.value! <= 0
                    const open = !joined || p.open === true || atZero
                    if (!everyMark && !open && !lone.has(p.date) && !p.mark) {
                      return null
                    }

                    return (
                      <g key={p.date}>
                        <Mark kind={s.kind} x={x(p.date)} y={y(p.value!)} open={open} title={`${dateLabel(p.date)}: ${valueLabel(p.value!)}${p.note ? `, ${p.note}` : ''}`} />
                        {p.mark && (
                          <text data-mark-text x={x(p.date) + 6} y={y(p.value!) - 6} fontSize="12" fill="#0f172a">{p.mark}</text>
                        )}
                      </g>
                    )
                  })}
                </g>
              )
            })}
          </svg>
        </div>

        <figcaption className="mt-2 flex flex-wrap items-center gap-x-5 gap-y-1 text-sm print:grayscale">
          {props.series.map((s) => {
            const on = !off.includes(s.key)
            const swatch = <Swatch kind={s.kind} open={s.joined === false} />
            return props.series.length === 1 ? (
              <span key={s.key} className="inline-flex items-center gap-1.5">{swatch}{s.label}</span>
            ) : (
              <label key={s.key} className="inline-flex items-center gap-1.5">
                <input
                  type="checkbox"
                  className="print:hidden"
                  aria-label={`Show ${s.label}`}
                  checked={on}
                  disabled={on && shown.length === 1}
                  onChange={() => setOff(on ? [...off, s.key] : off.filter((k) => k !== s.key))}
                />
                {swatch}
                {s.label}
              </label>
            )
          })}
          {shownSteps.map((step) => (
            <span key={step.key} className="inline-flex items-center gap-1.5 text-slate-600">
              <Swatch kind={step.kind} thin />
              {step.label}
            </span>
          ))}
          {shaded.length > 0 && props.shadedLabel && <span className="text-slate-600">{props.shadedLabel}</span>}
          {notes.map((note) => (
            <span key={note} className="text-slate-600">{note}</span>
          ))}
          {zeroOnLog && <span className="text-slate-600">0 shown at the bottom edge</span>}
        </figcaption>
      </div>

      <FiguresTable caption={`${title}: the figures`} series={shown} dateLabel={dateLabel} valueLabel={valueLabel} extra={props.extra} />
    </figure>
  )
}
