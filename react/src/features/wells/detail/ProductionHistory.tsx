import { useNavigate, useSearch } from '@tanstack/react-router'
import { Choice } from '@/components/charts/Choice'
import { dayNumber } from '@/components/charts/scale'
import { monthText, shortDate, TimeChart, type ChartSeries, type ChartStep } from '@/components/charts/TimeChart'
import { useWellHistory, wellHistoryRanges, type WellHistory, type WellHistoryPoint, type WellHistoryRange } from '@/features/production/api'
import { Section } from './Section'

const products = [
  { key: 'oil', label: 'Oil', unit: 'bbl/d', days: 'oilDays', net: 'netOil' },
  { key: 'water', label: 'Water', unit: 'bbl/d', days: 'waterDays', net: 'netWater' },
  { key: 'gas', label: 'Gas', unit: 'MCF/d', days: 'gasDays', net: 'netGas' },
] as const

const rangeLabels: Record<WellHistoryRange, string> = { days90: '90 days', year1: '1 year', years3: '3 years', all: 'All' }

const round2 = (value: number) => Math.round(value * 100) / 100

/**
 * The well's points as three lines. Completions are added together; a date on which any of them
 * has no figure has none. In net the net figure is used and never the gross one.
 */
export function historySeries(history: WellHistory, net: boolean): ChartSeries[] {
  const dates = everyDate([...new Set(history.points.map((x) => x.date))].sort(), history.monthly)
  const byDate = new Map<string, WellHistoryPoint[]>()
  for (const point of history.points) {
    byDate.set(point.date, [...(byDate.get(point.date) ?? []), point])
  }

  return products.map((product) => ({
    key: product.key,
    kind: product.key,
    label: `${net ? `Net ${product.label.toLowerCase()}` : product.label}, ${product.unit}`,
    points: dates.map((date) => {
      const rows = byDate.get(date)
      if (!rows) {
        return { date, value: null }
      }

      const values = rows.map((x) => (net ? (x[product.net] ?? null) : x[product.key]))
      const value = values.some((x) => x === null) ? null : round2(values.reduce<number>((sum, x) => sum + x!, 0))
      const rests = rows.reduce((sum, x) => sum + x[product.days], 0)
      const of = rows.reduce((sum, x) => sum + x.days, 0)
      const partly = history.monthly && value !== null && rests < of
      return { date, value, open: partly, note: partly ? `rests on ${rests} of ${of} days` : undefined }
    }),
  }))
}

const isoDay = (number: number) => new Date(number * 86_400_000).toISOString().slice(0, 10)

/**
 * The dates from the first to the last, with those in between that have no point put in, so that a
 * day the battery was not gauged, or a month with nothing allocated, is a gap and not a line across.
 */
function everyDate(dates: string[], monthly: boolean): string[] {
  if (dates.length < 2) {
    return dates
  }

  const all: string[] = []
  if (monthly) {
    let [year, month] = dates[0].split('-').map(Number)
    for (let date = dates[0]; date <= dates[dates.length - 1]; date = `${year}-${String(month).padStart(2, '0')}-01`) {
      all.push(date)
      month === 12 ? (year++, (month = 1)) : month++
    }
  } else {
    for (let day = dayNumber(dates[0]); day <= dayNumber(dates[dates.length - 1]); day++) {
      all.push(isoDay(day))
    }
  }

  return all
}

const dayBefore = (date: string) => isoDay(dayNumber(date) - 1)

/** Each product's target as spans of days inside the range. Where several completions have one, they are added. */
export function targetSteps(history: WellHistory): ChartStep[] {
  const steps: ChartStep[] = []
  for (const product of products) {
    const targets = history.targets
      .filter((x) => x[product.key] !== null)
      .map((x) => ({ from: x.from < history.from ? history.from : x.from, to: x.to === null || x.to > history.to ? history.to : x.to, value: x[product.key]! }))
      .filter((x) => x.from <= x.to)
    if (targets.length === 0) {
      continue
    }

    // Every day on which the set of targets in force changes starts a span.
    const starts = [...new Set(targets.flatMap((x) => [x.from, ...(x.to < history.to ? [isoDay(dayNumber(x.to) + 1)] : [])]))].sort()
    const spans = starts
      .map((from, index) => {
        const to = index + 1 < starts.length ? dayBefore(starts[index + 1]) : history.to
        const inForce = targets.filter((x) => x.from <= from && x.to >= to)
        return { from, to, value: round2(inForce.reduce((sum, x) => sum + x.value, 0)), any: inForce.length > 0 }
      })
      .filter((x) => x.any)
      .map(({ from, to, value }) => ({ from, to, value }))
    steps.push({ key: `${product.key}-target`, kind: product.key, label: `${product.label} target`, spans })
  }

  return steps
}

/**
 * A well's oil, water and gas per day over a range the reader picks, on a linear or a log scale.
 * Range and scale are kept in the address beside gross or net, so a link opens the same graph.
 */
export function ProductionHistory({ wellId, net }: { wellId: string; net: boolean }) {
  const search = useSearch({ strict: false }) as { range?: string; scale?: string }
  const range = wellHistoryRanges.includes(search.range as WellHistoryRange) ? (search.range as WellHistoryRange) : 'days90'
  const scale = search.scale === 'log' ? 'log' : 'linear'
  const navigate = useNavigate()
  const keep = (change: { range?: WellHistoryRange; scale?: 'linear' | 'log' }) =>
    void navigate({
      to: '.',
      search: ((prev: Record<string, unknown>) => {
        const nextRange = change.range ?? range
        const nextScale = change.scale ?? scale
        return { ...prev, range: nextRange === 'days90' ? undefined : nextRange, scale: nextScale === 'log' ? 'log' : undefined }
      }) as never,
      replace: true,
    })
  const query = useWellHistory(wellId, range)
  const history = query.data

  const choices = (
    <>
      <Choice label="Range" value={range} onChange={(x) => keep({ range: x })} options={wellHistoryRanges.map((x) => ({ value: x, label: rangeLabels[x] }))} />
      <Choice
        label="Scale"
        value={scale}
        onChange={(x) => keep({ scale: x })}
        options={[
          { value: 'linear', label: 'Linear' },
          { value: 'log', label: 'Log' },
        ]}
      />
    </>
  )

  let body
  if (!history) {
    body = query.isPending ? (
      <p role="status" className="text-sm text-slate-500">Loading…</p>
    ) : (
      <p role="alert" className="text-sm text-red-700">{query.error instanceof Error ? query.error.message : 'Something went wrong.'}</p>
    )
  } else if (history.points.length === 0) {
    body = <p className="text-sm text-slate-600">Nothing was allocated to this well in this range.</p>
  } else {
    const series = historySeries(history, net)
    if (series.every((s) => s.points.every((p) => p.value === null))) {
      body = (
        <p className="text-sm text-slate-600">
          {net ? 'There is nothing to draw: the net figure is blank on every day.' : 'There is nothing to draw: no day in this range was allocated.'}
        </p>
      )
    } else {
      const notes = [
        ...(series.some((s) => s.points.some((p) => p.open)) ? ['Open mark: a month resting on part of its days'] : []),
        ...(net && history.targets.length > 0 ? ['Targets are gross and are not drawn in Net'] : []),
      ]
      body = (
        <TimeChart
          title={net ? 'Net production history' : 'Production history'}
          from={history.from}
          to={history.to}
          series={series}
          steps={net ? [] : targetSteps(history)}
          scale={scale}
          unit="per day"
          notes={notes}
          dateLabel={history.monthly ? monthText : shortDate}
        />
      )
    }
  }

  return (
    <Section title="Production history" actions={choices}>
      {body}
    </Section>
  )
}
