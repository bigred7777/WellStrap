/** Where a value sits along an axis, from 0 at the low end to 1 at the high end, and the values to label. */
export type Scale = { at(value: number): number; ticks: number[]; minor: number[] }

export type TimeTick = { date: string; label: string }
export type TimeScale = { at(date: string): number; ticks: TimeTick[] }

const tidy = (value: number) => Number(value.toPrecision(12))

/** A step of 1, 2 or 5 times a power of ten that cuts the span into about five parts. */
function roundStep(span: number): number {
  const rough = span / 5
  const power = 10 ** Math.floor(Math.log10(rough))
  const unit = rough / power
  return tidy((unit <= 1 ? 1 : unit <= 2 ? 2 : unit <= 5 ? 5 : 10) * power)
}

export function linearScale(values: number[], options: { includeZero?: boolean } = {}): Scale {
  const includeZero = options.includeZero ?? true
  const real = values.filter((x) => Number.isFinite(x))
  let low = real.length === 0 ? 0 : Math.min(...real)
  let high = real.length === 0 ? 0 : Math.max(...real)
  if (includeZero) {
    low = Math.min(0, low)
    high = Math.max(0, high)
  }

  if (low === high) {
    if (low === 0) {
      return { at: (value) => clamp(value), ticks: [0, 1], minor: [] }
    }

    // Every value is the same: give it room on both sides.
    const room = Math.abs(low) * 0.1
    low -= room
    high += room
  }

  const step = roundStep(high - low)
  const first = tidy(Math.floor(low / step) * step)
  const last = tidy(Math.ceil(high / step) * step)
  const ticks: number[] = []
  for (let value = first; value <= last + step / 2; value = tidy(value + step)) {
    ticks.push(value)
  }

  return { at: (value) => clamp((value - first) / (last - first)), ticks, minor: [] }
}

/** Decades. A value of zero or less has no place on it and is put at the low end. */
export function logScale(values: number[]): Scale {
  const real = values.filter((x) => Number.isFinite(x) && x > 0)
  const low = real.length === 0 ? 0 : Math.floor(Math.log10(Math.min(...real)) + 1e-9)
  let high = real.length === 0 ? 1 : Math.ceil(Math.log10(Math.max(...real)) - 1e-9)
  if (high <= low) {
    high = low + 1
  }

  const ticks: number[] = []
  const minor: number[] = []
  for (let power = low; power <= high; power++) {
    const decade = tidy(10 ** power)
    ticks.push(decade)
    if (power < high) {
      minor.push(tidy(decade * 2), tidy(decade * 5))
    }
  }

  return { at: (value) => (value > 0 ? clamp((Math.log10(value) - low) / (high - low)) : 0), ticks, minor }
}

const clamp = (value: number) => Math.min(1, Math.max(0, value))

const monthNames = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec']

/** Days since 1970 for a yyyy-mm-dd date, with no time zone in it. */
export function dayNumber(date: string): number {
  const [year, month, day] = date.split('-').map(Number)
  return Math.round(Date.UTC(year, month - 1, day) / 86_400_000)
}

const iso = (year: number, month: number, day: number) => `${year}-${String(month).padStart(2, '0')}-${String(day).padStart(2, '0')}`

/** Dates given as yyyy-mm-dd. The ticks thin out as the range grows. */
export function timeScale(from: string, to: string): TimeScale {
  const start = dayNumber(from)
  const end = dayNumber(to)
  const [fromYear, fromMonth] = from.split('-').map(Number)
  const [toYear, toMonth] = to.split('-').map(Number)
  const at = (date: string) => (end === start ? 0.5 : (dayNumber(date) - start) / (end - start))
  const within = (date: string) => dayNumber(date) >= start && dayNumber(date) <= end

  if (end === start) {
    const [, month, day] = from.split('-').map(Number)
    return { at, ticks: [{ date: from, label: `${monthNames[month - 1]} ${day}` }] }
  }

  const days = end - start
  const ticks: TimeTick[] = []
  const eachMonth = (visit: (year: number, month: number) => void) => {
    for (let year = fromYear, month = fromMonth; year < toYear || (year === toYear && month <= toMonth); month === 12 ? (year++, (month = 1)) : month++) {
      visit(year, month)
    }
  }

  if (days <= 45) {
    eachMonth((year, month) => {
      for (const day of [1, 5, 10, 15, 20, 25]) {
        const date = iso(year, month, day)
        if (within(date)) {
          ticks.push({ date, label: `${monthNames[month - 1]} ${day}` })
        }
      }
    })
    // A range that ends with its month says so.
    const [, , lastDay] = to.split('-').map(Number)
    if (lastDay > 25 && lastDay === new Date(Date.UTC(toYear, toMonth, 0)).getUTCDate()) {
      ticks.push({ date: to, label: `${monthNames[toMonth - 1]} ${lastDay}` })
    }
  } else if (days <= 120) {
    eachMonth((year, month) => {
      for (const day of [1, 15]) {
        const date = iso(year, month, day)
        if (within(date)) {
          ticks.push({ date, label: `${monthNames[month - 1]} ${day}` })
        }
      }
    })
  } else if (days <= 550) {
    eachMonth((year, month) => {
      const date = iso(year, month, 1)
      if (within(date)) {
        ticks.push({ date, label: month === 1 || ticks.length === 0 ? `${monthNames[month - 1]} ${year}` : monthNames[month - 1] })
      }
    })
  } else if (days <= 5 * 366) {
    eachMonth((year, month) => {
      const date = iso(year, month, 1)
      if ((month === 1 || month === 7) && within(date)) {
        ticks.push({ date, label: month === 1 ? `Jan ${year}` : 'Jul' })
      }
    })
  } else {
    const first = fromMonth === 1 && from.endsWith('-01') ? fromYear : fromYear + 1
    const every = Math.max(1, Math.ceil((toYear - first + 1) / 10))
    for (let year = first; year <= toYear; year += every) {
      ticks.push({ date: iso(year, 1, 1), label: String(year) })
    }
  }

  return { at, ticks }
}
