import { formatDate } from '@/features/wells/format'
import { columnTypes, type Cell, type ReportColumn } from './api'

const whole = new Intl.NumberFormat('en-US', { maximumFractionDigits: 0 })
const month = new Intl.DateTimeFormat('en-US', { month: 'short', year: 'numeric', timeZone: 'UTC' })
const moment = new Intl.DateTimeFormat('en-US', { month: 'short', day: 'numeric', year: 'numeric', hour: 'numeric', minute: '2-digit' })

export const count = (value: number) => whole.format(value)

/** A cell as it is shown: dates and months in words, numbers with their thousands and the column's decimals. */
export function cellText(column: ReportColumn, value: Cell | undefined): string {
  if (value === null || value === undefined || value === '') {
    return ''
  }

  if (typeof value === 'boolean') {
    return value ? 'Yes' : 'No'
  }

  switch (column.type) {
    case columnTypes.date:
      return typeof value === 'string' ? formatDate(value.slice(0, 10)) : String(value)
    case columnTypes.month:
      return typeof value === 'string' ? month.format(new Date(`${value.slice(0, 7)}-01T00:00:00Z`)) : String(value)
    case columnTypes.integer:
      return typeof value === 'number' ? whole.format(value) : String(value)
    case columnTypes.number:
      return typeof value === 'number'
        ? new Intl.NumberFormat('en-US', { minimumFractionDigits: column.decimals, maximumFractionDigits: column.decimals }).format(value)
        : String(value)
    default:
      return String(value)
  }
}

export const isNumeric = (column: ReportColumn) => column.type === columnTypes.integer || column.type === columnTypes.number

/** When a report was run, by the reader's clock: "Dec 9, 2026 5:44 PM". */
export const ranAt = (iso: string) => moment.format(new Date(iso)).replace(/, (\d+:\d+)/, ' $1')
