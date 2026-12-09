import { Link } from '@tanstack/react-router'
import { Fragment } from 'react'
import { AccessNote } from '@/features/access/AccessNote'
import { ErrorMessage } from '@/components/ui/error-message'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { formatDate, todayIso } from '@/features/wells/format'
import { GaugingViews } from './GaugingViews'
import { useTestBatteries, type TestBattery } from './testsApi'

/** The batteries with how recently their wells were tested. A battery opens today's test sheet. */
export function TestBatteriesPage() {
  const batteries = useTestBatteries()
  const today = todayIso()
  const all = batteries.data ?? []
  const hasRoutes = all.some((x) => x.routeName)

  // The server sends batteries by route and then name; a group starts where the route changes.
  const groups: { route: string; rows: TestBattery[] }[] = []
  for (const row of all) {
    const route = row.routeName ?? 'No route'
    if (groups.length === 0 || groups[groups.length - 1].route !== route) {
      groups.push({ route, rows: [] })
    }

    groups[groups.length - 1].rows.push(row)
  }

  return (
    <div>
      <h1 className="text-2xl font-semibold">Gauging</h1>
      <div className="mt-3">
        <AccessNote />
      </div>
      <GaugingViews />
      <p className="my-4 text-sm text-slate-600">
        Well tests by battery. Open a battery to enter the tests of its wells for a day. A well counts as tested recently when it has
        a test in the last 35 days.
      </p>

      <ErrorMessage error={batteries.error} />
      {batteries.isPending && <p role="status" className="text-sm text-slate-500">Loading batteries…</p>}
      {batteries.data && all.length === 0 && <p className="text-sm text-slate-600">There are no active batteries.</p>}

      {all.length > 0 && (
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>Battery</TableHead>
              <TableHead className="text-right">Producing wells</TableHead>
              <TableHead>Tested recently</TableHead>
              <TableHead>Latest test</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {groups.map((group) => (
              <Fragment key={group.route}>
                {hasRoutes && (
                  <TableRow>
                    <th colSpan={4} scope="colgroup" className="bg-slate-50 px-4 pt-3 pb-1 text-left text-xs font-bold tracking-wide text-slate-600 uppercase">
                      {group.route}
                    </th>
                  </TableRow>
                )}
                {group.rows.map((row) => (
                  <TableRow key={row.id}>
                    <TableCell className="font-medium">
                      <Link
                        to="/gauging/tests/$batteryId/$date"
                        params={{ batteryId: row.id, date: today }}
                        className="text-brand-700 underline-offset-2 hover:underline"
                      >
                        {row.name}
                      </Link>
                    </TableCell>
                    <TableCell className="text-right tabular-nums">{row.wellCount}</TableCell>
                    <TableCell>
                      {row.wellCount === 0 ? (
                        <span className="text-slate-400">—</span>
                      ) : (
                        <span
                          className={`inline-flex rounded-full px-2.5 py-0.5 text-xs font-semibold ${
                            row.testedRecently === row.wellCount ? 'bg-emerald-100 text-emerald-800' : 'bg-amber-100 text-amber-800'
                          }`}
                        >
                          {row.testedRecently} of {row.wellCount}
                        </span>
                      )}
                    </TableCell>
                    <TableCell>{row.latestTest ? formatDate(row.latestTest) : <span className="text-slate-400">never</span>}</TableCell>
                  </TableRow>
                ))}
              </Fragment>
            ))}
          </TableBody>
        </Table>
      )}
    </div>
  )
}
