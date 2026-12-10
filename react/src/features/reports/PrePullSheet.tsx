import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import type { ReportResult } from './api'
import { cellText, isNumeric } from './format'

/**
 * A report that is a sheet about one thing: its facts, then its sections in order. Each section is
 * one of the report's groups; a section draws only the columns it has something in, so a list of
 * perforations is not padded with the columns of a tubing tally. On paper it is the page itself.
 */
export function PrePullSheet({ result }: { result: ReportResult }) {
  const sheet = result.sheet!
  const columns = result.info.columns

  return (
    <article aria-label={`${result.info.title} · ${sheet.heading}`} className="space-y-4">
      <header className="flex flex-wrap items-baseline justify-between gap-2 border-b-2 border-slate-900 pb-2">
        <h2 className="text-lg font-semibold">
          {result.info.title} · {sheet.heading}
        </h2>
        <p className="text-sm text-slate-700">{sheet.subheading}</p>
      </header>

      <dl className="grid grid-cols-2 gap-x-6 gap-y-2 sm:grid-cols-4">
        {sheet.facts.map((fact) => (
          <div key={fact.label}>
            <dt className="text-xs uppercase tracking-wide text-slate-500">{fact.label}</dt>
            <dd className="text-sm font-medium">{fact.value}</dd>
          </div>
        ))}
      </dl>

      {sheet.sections.map((section) => {
        const rows = result.groups.find((x) => x.heading === section.title)?.rows ?? []
        const used = columns.map((_, index) => index).filter((index) => rows.some((row) => row.cells[index] !== null && row.cells[index] !== undefined && row.cells[index] !== ''))
        return (
          <section key={section.title} aria-label={section.title} className="break-inside-avoid">
            <h3 className="mb-1 text-xs font-semibold uppercase tracking-wide text-slate-700">{section.title}</h3>
            {rows.length === 0 ? (
              <p className="text-sm text-slate-600">{section.emptyText ?? 'None.'}</p>
            ) : (
              <Table>
                <TableHeader>
                  <TableRow>
                    {used.map((index) => (
                      <TableHead key={columns[index].key} className={isNumeric(columns[index]) ? 'text-right' : ''}>
                        {columns[index].label}
                      </TableHead>
                    ))}
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {rows.map((row, at) => (
                    <TableRow key={at}>
                      {used.map((index) => (
                        <TableCell key={columns[index].key} className={isNumeric(columns[index]) ? 'text-right tabular-nums' : ''}>
                          {cellText(columns[index], row.cells[index])}
                        </TableCell>
                      ))}
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            )}
          </section>
        )
      })}
    </article>
  )
}
