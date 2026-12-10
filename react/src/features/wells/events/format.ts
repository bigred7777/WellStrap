const months = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec']

/**
 * An event's time as it was typed: "Dec 8, 2026, 2:30 PM". The text is read as it stands, never through
 * a Date, so it shows the same hour in every browser.
 */
export function formatTime(time: string | null | undefined): string {
  const match = time?.match(/^(\d{4})-(\d\d)-(\d\d)T(\d\d):(\d\d)/)
  if (!match) {
    return ''
  }

  const [, year, month, day, hour, minute] = match
  const h = Number(hour)
  return `${months[Number(month) - 1]} ${Number(day)}, ${year}, ${h % 12 === 0 ? 12 : h % 12}:${minute} ${h < 12 ? 'AM' : 'PM'}`
}

/** A time as the date input and the time input hold it. */
export function splitTime(time: string | null | undefined): { date: string; time: string } {
  const match = time?.match(/^(\d{4}-\d\d-\d\d)T(\d\d:\d\d)/)
  return match ? { date: match[1], time: match[2] } : { date: '', time: '' }
}

/** The two inputs as one time with no zone; null unless both are filled. */
export function joinTime(date: string, time: string): string | null {
  return date && time ? `${date}T${time}:00` : null
}

/** Now, where the user is, as the two inputs hold it. */
export function nowLocal(): { date: string; time: string } {
  const now = new Date()
  const two = (n: number) => String(n).padStart(2, '0')
  return { date: `${now.getFullYear()}-${two(now.getMonth() + 1)}-${two(now.getDate())}`, time: `${two(now.getHours())}:${two(now.getMinutes())}` }
}

export function formatHours(hours: number | null | undefined): string {
  return hours == null ? '' : hours.toFixed(1)
}

/** How long a well has been down, for a glance: "16 h", "1 d 9 h". */
export function downFor(hours: number | null | undefined): string {
  if (hours == null) {
    return ''
  }

  const whole = Math.floor(hours)
  if (whole < 1) {
    return 'under 1 h'
  }

  const days = Math.floor(whole / 24)
  const rest = whole % 24
  return [days > 0 ? `${days} d` : '', rest > 0 ? `${rest} h` : ''].filter(Boolean).join(' ')
}
