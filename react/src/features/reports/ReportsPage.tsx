import { Link } from '@tanstack/react-router'
import { useState } from 'react'
import { AccessNote } from '@/features/access/AccessNote'
import { ErrorMessage } from '@/components/ui/error-message'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { reportGroups, useReports, type ReportGroupValue } from './api'

/** The groups in the order people reach for them: what the batteries and wells made first, the reference lists after. */
export const groupOrder: { group: ReportGroupValue; name: string }[] = [
  { group: reportGroups.batteryProduction, name: 'Battery production' },
  { group: reportGroups.wellProduction, name: 'Well production' },
  { group: reportGroups.injection, name: 'Injection' },
  { group: reportGroups.regulatory, name: 'Regulatory' },
  { group: reportGroups.wells, name: 'Wells' },
  { group: reportGroups.jobCosts, name: 'Job costs' },
  { group: reportGroups.drilling, name: 'Drilling' },
  { group: reportGroups.downhole, name: 'Downhole' },
]

/** Every report the user may run, by group. */
export function ReportsPage() {
  const [find, setFind] = useState('')
  const query = useReports()
  const all = query.data ?? []
  const wanted = find.trim().toLowerCase()
  const shown = all.filter((x) => wanted === '' || x.title.toLowerCase().includes(wanted) || x.description.toLowerCase().includes(wanted))

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-end gap-4">
        <div>
          <h1 className="text-2xl font-semibold">Reports</h1>
          <p className="mt-1 text-sm text-slate-600">
            Every report covers the wells and batteries you can see. Each opens on screen, prints, and downloads as an Excel workbook.
          </p>
        </div>
        <div className="ml-auto w-64">
          <Label htmlFor="report-find">Find a report</Label>
          <Input id="report-find" type="search" value={find} onChange={(event) => setFind(event.target.value)} />
        </div>
      </div>
      <AccessNote />

      {query.isPending && <p role="status" className="text-sm text-slate-500">Loading reports…</p>}
      {query.error && <ErrorMessage error={query.error} />}
      {query.data && all.length === 0 && (
        <p className="text-sm text-slate-600">There are no reports you can run. An administrator decides which kinds of report your role may see.</p>
      )}
      {all.length > 0 && shown.length === 0 && <p className="text-sm text-slate-600">No report matches &quot;{find.trim()}&quot;.</p>}

      <div className="grid gap-4 lg:grid-cols-2">
        {groupOrder.map(({ group, name }) => {
          const reports = shown.filter((x) => x.group === group)
          if (reports.length === 0) {
            return null
          }

          return (
            <section key={group} aria-label={name} className="rounded-xl border border-slate-200 bg-white p-5">
              <h2 className="mb-2 text-lg font-semibold">{name}</h2>
              {group === reportGroups.regulatory && (
                <p className="mb-2 text-sm text-slate-600">
                  <Link to="/reports/regulatory" className="font-medium text-brand-700 underline">
                    Regulatory month
                  </Link>
                  . What is not ready for the month, the statement by regulatory ID, and the file.
                </p>
              )}
              <ul className="divide-y divide-slate-100">
                {reports.map((report) => (
                  <li key={report.key} className="py-2">
                    <Link to="/reports/$key" params={{ key: report.key }} className="font-medium text-brand-700 hover:underline">
                      {report.title}
                    </Link>
                    <p className="text-sm text-slate-600">{report.description}</p>
                  </li>
                ))}
              </ul>
            </section>
          )
        })}
      </div>
    </div>
  )
}
