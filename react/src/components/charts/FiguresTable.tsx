import type { ChartSeries } from './TimeChart'

/**
 * A chart's points as a table. Hidden from sight on screen, where the page's own tables
 * have the figures, and shown on paper and to screen readers.
 */
export function FiguresTable({
  caption,
  series,
  dateLabel,
  valueLabel,
  extra,
}: {
  caption: string
  series: ChartSeries[]
  dateLabel(date: string): string
  valueLabel(value: number): string
  extra?: { label: string; of(date: string): string }
}) {
  const dates = [...new Set(series.flatMap((x) => x.points.map((p) => p.date)))].sort()
  const at = new Map(series.map((x) => [x.key, new Map(x.points.map((p) => [p.date, p]))]))
  const notes = (date: string) =>
    series
      .map((x) => ({ label: x.label.split(',')[0], note: at.get(x.key)!.get(date)?.note }))
      .filter((x) => x.note)
      .map((x) => (series.length > 1 ? `${x.label}: ${x.note}` : x.note))
  const anyNotes = dates.some((date) => notes(date).length > 0)
  const cell = 'px-2 py-1 text-right tabular-nums'

  return (
    <div className="sr-only print:not-sr-only print:mt-3">
      <table aria-label={caption} className="w-full text-xs">
        <thead>
          <tr className="border-b border-slate-300">
            <th scope="col" className="px-2 py-1 text-left">Date</th>
            {series.map((x) => (
              <th key={x.key} scope="col" className={cell}>{x.label}</th>
            ))}
            {extra && <th scope="col" className="px-2 py-1 text-left">{extra.label}</th>}
            {anyNotes && <th scope="col" className="px-2 py-1 text-left">Notes</th>}
          </tr>
        </thead>
        <tbody>
          {dates.map((date) => (
            <tr key={date} className="border-b border-slate-200">
              <th scope="row" className="px-2 py-1 text-left font-normal">{dateLabel(date)}</th>
              {series.map((x) => {
                const value = at.get(x.key)!.get(date)?.value
                return (
                  <td key={x.key} className={cell}>{value === null || value === undefined ? '—' : valueLabel(value)}</td>
                )
              })}
              {extra && <td className="px-2 py-1">{extra.of(date)}</td>}
              {anyNotes && <td className="px-2 py-1">{notes(date).join('; ')}</td>}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}
