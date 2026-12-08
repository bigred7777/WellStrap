/** An API number as people write it: 42-501-12345, with -00 pairs for the wellbore and completion digits. */
export function formatApiNumber(digits: string | null | undefined): string {
  if (!digits) {
    return ''
  }

  const parts = [digits.slice(0, 2), digits.slice(2, 5), digits.slice(5, 10)]
  if (digits.length >= 12) {
    parts.push(digits.slice(10, 12))
  }

  if (digits.length >= 14) {
    parts.push(digits.slice(12, 14))
  }

  return parts.join('-')
}

const dateFormat = new Intl.DateTimeFormat('en-US', { year: 'numeric', month: 'short', day: 'numeric', timeZone: 'UTC' })

/** A date the server sent as YYYY-MM-DD, written out. It is a calendar date, so no time zone applies. */
export function formatDate(isoDate: string): string {
  return dateFormat.format(new Date(`${isoDate}T00:00:00Z`))
}

/** Today's calendar date where the user is, as YYYY-MM-DD. */
export function todayIso(): string {
  const now = new Date()
  const month = String(now.getMonth() + 1).padStart(2, '0')
  const day = String(now.getDate()).padStart(2, '0')
  return `${now.getFullYear()}-${month}-${day}`
}

export function wellName(leaseName: string, wellNumber: string): string {
  return `${leaseName} # ${wellNumber}`
}

/** A number field's text as the API wants it: a number, or null when left blank. */
export function numberOrNull(text: string): number | null {
  const trimmed = text.trim()
  if (trimmed === '') {
    return null
  }

  const value = Number(trimmed)
  return Number.isFinite(value) ? value : null
}

export function textOrNull(text: string): string | null {
  const trimmed = text.trim()
  return trimmed === '' ? null : trimmed
}
