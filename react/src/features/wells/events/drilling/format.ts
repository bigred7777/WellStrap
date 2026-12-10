const whole = new Intl.NumberFormat('en-US', { maximumFractionDigits: 1 })
const oneDecimal = new Intl.NumberFormat('en-US', { minimumFractionDigits: 1, maximumFractionDigits: 1 })
const twoDecimals = new Intl.NumberFormat('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 })

/** A depth or a footage: "5,120", or "1,849.5" when it has a tenth. Nothing for a figure that was not entered. */
export const feet = (value: number | null | undefined): string => (value == null ? '' : whole.format(value))

/** "24.0" */
export const tenths = (value: number | null | undefined): string => (value == null ? '' : oneDecimal.format(value))

/** A time-log line's hours: "8.50" */
export const logHours = (value: number | null | undefined): string => (value == null ? '' : twoDecimals.format(value))

/** A figure as typed, for a form field. */
export const typed = (value: number | null | undefined): string => (value == null ? '' : String(value))

/** "14:30:00" as "2:30 PM". */
export function clock(time: string | null | undefined): string {
  if (!time) {
    return ''
  }

  const [hour, minute] = time.split(':').map(Number)
  return `${hour % 12 === 0 ? 12 : hour % 12}:${String(minute).padStart(2, '0')} ${hour < 12 ? 'AM' : 'PM'}`
}

/** "14:30:00" as the "14:30" a time field holds, and back. */
export const toField = (time: string | null | undefined): string => (time ? time.slice(0, 5) : '')
export const fromField = (value: string): string => `${value}:00`

/**
 * What a typed end time means on a day that starts at <paramref name="start"/> and whose line before
 * ends at <paramref name="previous"/>: whether it falls on the next day, and how many hours it adds.
 * Null when it would not come after the line before.
 */
export function lineInWords(start: string, previous: string | null, to: string): { nextDay: boolean; hours: number } | null {
  const minutes = (time: string) => {
    const [hour, minute] = time.split(':').map(Number)
    return hour * 60 + minute
  }
  const after = (time: string) => {
    const gap = minutes(time) - minutes(start)
    return gap <= 0 ? gap + 1440 : gap
  }
  if (!/^\d{2}:\d{2}/.test(to)) {
    return null
  }

  const end = after(to)
  const begin = previous === null ? 0 : after(previous)
  return end > begin ? { nextDay: minutes(start) + end >= 1440, hours: (end - begin) / 60 } : null
}
