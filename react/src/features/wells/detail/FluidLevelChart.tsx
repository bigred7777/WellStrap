import { useState } from 'react'
import { Choice } from '@/components/charts/Choice'
import { TimeChart, type ChartPoint, type ChartSeries } from '@/components/charts/TimeChart'
import { fluidLevelKinds, type FluidLevel } from './api'
import { Section } from './Section'
import { CompletionChoice, rangeStart, yearsRangeOptions, type YearsRange } from './TestsChart'

/**
 * A completion's depth to fluid over time, with depth running downward so that a falling level
 * falls on the page. Producing levels are joined; static levels stand apart as open marks.
 * Nothing for a well with fewer than two levels.
 */
export function FluidLevelChart({ completions, levels }: { completions: { id: string; label: string }[]; levels: FluidLevel[] }) {
  const [range, setRange] = useState<YearsRange>('years3')
  const shot = completions.filter((x) => levels.some((l) => l.completionId === x.id))
  const [picked, setPicked] = useState<string | null>(null)
  const completionId = shot.some((x) => x.id === picked) ? picked! : shot[0]?.id
  if (levels.length < 2) {
    return null
  }

  const start = rangeStart(range)
  const drawn = levels
    .filter((x) => x.completionId === completionId && (start === null || x.date >= start))
    .sort((a, b) => a.date.localeCompare(b.date))
  const point = (x: FluidLevel): ChartPoint => ({ date: x.date, value: x.depth, mark: x.isStable ? undefined : '?', note: x.isStable ? undefined : 'not stable' })
  const producing = drawn.filter((x) => x.kind === fluidLevelKinds.producing)
  const resting = drawn.filter((x) => x.kind !== fluidLevelKinds.producing)
  const series: ChartSeries[] = [
    ...(producing.length > 0 ? [{ key: 'producing', kind: 'level' as const, label: 'Producing level', points: producing.map(point) }] : []),
    ...(resting.length > 0 ? [{ key: 'static', kind: 'level' as const, label: 'Static level', points: resting.map(point), joined: false }] : []),
  ]
  const name = shot.length > 1 ? `, ${shot.find((x) => x.id === completionId)!.label}` : ''

  return (
    <Section
      title="Fluid level over time"
      actions={
        <>
          <CompletionChoice id="fluid-level-chart-completion" completions={shot} value={completionId} onChange={setPicked} />
          <Choice<YearsRange> label="Range" value={range} onChange={setRange} options={yearsRangeOptions} />
        </>
      }
    >
      {drawn.length < 2 ? (
        <p className="text-sm text-slate-600">A graph needs at least two fluid levels in this range.</p>
      ) : (
        <TimeChart
          title={`Fluid level over time${name}`}
          from={drawn[0].date}
          to={drawn[drawn.length - 1].date}
          series={series}
          depth
          unit="depth to fluid, ft"
          notes={drawn.some((x) => !x.isStable) ? ['? beside a mark: the shot was not stable'] : []}
        />
      )}
    </Section>
  )
}
