import { Fragment } from 'react'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import type { Cell, ReportResult } from './api'
import { cellText, isNumeric } from './format'

/** A report's rows: groups with a heading and a subtotal each, and a total of everything at the foot. */
export function ReportTable({ result }: { result: ReportResult }) {
  const columns = result.info.columns
  const align = (index: number) => (isNumeric(columns[index]) ? 'text-right tabular-nums' : '')

  // The label of a row of sums takes the first column; a sum that falls there gives way to it.
  const sums = (label: string, values: Cell[], className: string) => (
    <TableRow className={className}>
      {columns.map((column, index) => (
        <TableCell key={column.key} className={`font-semibold ${index === 0 ? '' : align(index)}`}>
          {index === 0 ? label : cellText(column, values[index])}
        </TableCell>
      ))}
    </TableRow>
  )

  return (
    <Table aria-label={result.info.title}>
      <TableHeader>
        <TableRow>
          {columns.map((column, index) => (
            <TableHead key={column.key} className={align(index)}>
              {column.label}
            </TableHead>
          ))}
        </TableRow>
      </TableHeader>
      <TableBody>
        {result.groups.map((group, at) => (
          <Fragment key={`${at}:${group.heading}`}>
            {group.heading !== null && (
              <TableRow className="bg-slate-50 print:break-after-avoid">
                <TableCell colSpan={columns.length} className="font-semibold text-slate-900">
                  {group.heading}
                </TableCell>
              </TableRow>
            )}
            {group.rows.map((row, index) => {
              // A note ("est.") sits by the first figure of its row.
              const noted = row.note ? columns.findIndex(isNumeric) : -1
              return (
                <TableRow key={index}>
                  {columns.map((column, cell) => (
                    <TableCell key={column.key} className={align(cell)}>
                      {cellText(column, row.cells[cell])}
                      {row.note && cell === (noted === -1 ? columns.length - 1 : noted) && <span className="ml-1 text-xs text-amber-700"> {row.note}</span>}
                    </TableCell>
                  ))}
                </TableRow>
              )
            })}
            {group.subtotals && group.heading !== null && sums(`${group.heading} total`, group.subtotals, 'border-b-2 border-slate-200')}
          </Fragment>
        ))}
        {result.totals && sums('Total', result.totals, 'border-t-2 border-slate-900')}
      </TableBody>
    </Table>
  )
}
