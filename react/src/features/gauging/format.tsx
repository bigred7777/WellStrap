const volumeFormat = new Intl.NumberFormat('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 })
const wholeFormat = new Intl.NumberFormat('en-US', { maximumFractionDigits: 2 })
const shortDate = new Intl.DateTimeFormat('en-US', { month: 'short', day: 'numeric', timeZone: 'UTC' })
const longDate = new Intl.DateTimeFormat('en-US', { weekday: 'long', year: 'numeric', month: 'long', day: 'numeric', timeZone: 'UTC' })

/** Barrels: 1,203.74. */
export function barrels(value: number): string {
  return volumeFormat.format(value)
}

/** Gas in MCF, and meter readings: whole numbers stay whole. */
export function plain(value: number): string {
  return wholeFormat.format(value)
}

/** "Dec 7" for a YYYY-MM-DD date. */
export function dayText(isoDate: string): string {
  return shortDate.format(new Date(`${isoDate}T00:00:00Z`))
}

/** "Tuesday, December 8, 2026". */
export function longDayText(isoDate: string): string {
  return longDate.format(new Date(`${isoDate}T00:00:00Z`))
}

/** Marks a figure that rests on an estimate. */
export function Est() {
  return (
    <abbr title="Estimated across days that were not entered" className="ml-1 rounded bg-amber-100 px-1 text-[11px] font-semibold text-amber-800 no-underline">
      est.
    </abbr>
  )
}

/** A day's figure in a table cell: a dash for none, red when negative, "est." when estimated. */
export function Figure({ value, estimated, gas }: { value: number | null | undefined; estimated?: boolean; gas?: boolean }) {
  if (value === null || value === undefined) {
    return <span className="text-slate-400">—</span>
  }

  return (
    <>
      <span className={value < 0 ? 'font-semibold text-red-700' : undefined}>{gas ? plain(value) : barrels(value)}</span>
      {estimated && <Est />}
    </>
  )
}
