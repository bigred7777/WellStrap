import { useState } from 'react'
import { Choice } from '@/components/charts/Choice'
import { TimeChart, type ChartSeries } from '@/components/charts/TimeChart'
import { completionPart, type EntryCompletion, type WellTest } from '@/features/gauging/testsApi'
import { todayIso } from '../format'
import { Section } from './Section'

export type YearsRange = 'year1' | 'years3' | 'all'

export const yearsRangeOptions: { value: YearsRange; label: string }[] = [
  { value: 'year1', label: '1 year' },
  { value: 'years3', label: '3 years' },
  { value: 'all', label: 'All' },
]

/** The first day a range reaches back to, or null for all. */
export function rangeStart(range: YearsRange): string | null {
  if (range === 'all') {
    return null
  }

  const today = todayIso()
  return `${Number(today.slice(0, 4)) - (range === 'year1' ? 1 : 3)}${today.slice(4)}`
}

/** A choice of completion for a graph that draws one at a time. Nothing when the well has one. */
export function CompletionChoice({ id, completions, value, onChange }: { id: string; completions: { id: string; label: string }[]; value: string; onChange(value: string): void }) {
  if (completions.length < 2) {
    return null
  }

  return (
    <label htmlFor={id} className="inline-flex items-center gap-2 text-sm text-slate-600 print:hidden">
      Completion
      <select id={id} value={value} onChange={(e) => onChange(e.target.value)} className="rounded-md border border-slate-300 bg-white px-2 py-1 text-sm text-slate-900">
        {completions.map((x) => (
          <option key={x.id} value={x.id}>
            {x.label}
          </option>
        ))}
      </select>
    </label>
  )
}

const rates = [
  { key: 'oil', label: 'Oil, bbl/d', of: (x: WellTest) => x.oilRate },
  { key: 'water', label: 'Water, bbl/d', of: (x: WellTest) => x.waterRate },
  { key: 'gas', label: 'Gas, MCF/d', of: (x: WellTest) => x.gasRate },
] as const

/** A completion's test rates over time, one point a test. Nothing for a well with fewer than two tests. */
export function TestsChart({ completions, tests }: { completions: EntryCompletion[]; tests: WellTest[] }) {
  const [range, setRange] = useState<YearsRange>('years3')
  const [scale, setScale] = useState<'linear' | 'log'>('linear')
  const tested = completions.filter((x) => tests.some((t) => t.completionId === x.completionId))
  const [picked, setPicked] = useState<string | null>(null)
  const completionId = tested.some((x) => x.completionId === picked) ? picked! : tested[0]?.completionId
  const ofCompletion = tests.filter((x) => x.completionId === completionId)
  if (tests.length < 2) {
    return null
  }

  const start = rangeStart(range)
  const drawn = ofCompletion.filter((x) => start === null || x.date >= start).sort((a, b) => a.date.localeCompare(b.date))
  const series: ChartSeries[] = rates.map((rate) => ({
    key: rate.key,
    kind: rate.key,
    label: rate.label,
    points: drawn.map((x) => ({ date: x.date, value: rate.of(x), open: !x.useForAllocation, note: x.useForAllocation ? undefined : 'not used for allocation' })),
  }))
  const name = tested.length > 1 ? `, ${completionPart(tested.find((x) => x.completionId === completionId)!.name)}` : ''

  return (
    <Section
      title="Tests over time"
      actions={
        <>
          <CompletionChoice
            id="tests-chart-completion"
            completions={tested.map((x) => ({ id: x.completionId, label: completionPart(x.name) }))}
            value={completionId}
            onChange={setPicked}
          />
          <Choice<YearsRange> label="Range" value={range} onChange={setRange} options={yearsRangeOptions} />
          <Choice<'linear' | 'log'>
            label="Scale"
            value={scale}
            onChange={setScale}
            options={[
              { value: 'linear', label: 'Linear' },
              { value: 'log', label: 'Log' },
            ]}
          />
        </>
      }
    >
      {drawn.length < 2 ? (
        <p className="text-sm text-slate-600">A graph needs at least two tests in this range.</p>
      ) : (
        <TimeChart
          title={`Tests over time${name}`}
          from={drawn[0].date}
          to={drawn[drawn.length - 1].date}
          series={series}
          scale={scale}
          unit="per day"
          notes={drawn.some((x) => !x.useForAllocation) ? ['Open mark: a test not used for allocation'] : []}
        />
      )}
    </Section>
  )
}
