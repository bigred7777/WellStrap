import { Link, useNavigate, useSearch } from '@tanstack/react-router'
import { Fragment, useEffect } from 'react'
import { AccessNote } from '@/features/access/AccessNote'
import { Button } from '@/components/ui/button'
import { ErrorMessage } from '@/components/ui/error-message'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Select } from '@/components/ui/select'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { todayIso } from '@/features/wells/format'
import { usePermission } from '@/lib/permissions'
import { dayStates, useGaugingBatteries, type BatteryDay } from './api'
import { dayText, Figure, longDayText } from './format'
import { GaugingViews } from './GaugingViews'
import { addDays } from './math'
import { parseGaugingSearch, type GaugingSearch } from './search'

const stateLabels = { 0: 'Not started', 1: 'Started', 2: 'Done' } as const
const stateClasses = {
  0: 'bg-slate-100 text-slate-600',
  1: 'bg-amber-100 text-amber-800',
  2: 'bg-emerald-100 text-emerald-800',
} as const

/** What is worth saying about a battery's day beyond its figures. */
function notes(row: BatteryDay): string[] {
  const result: string[] = []
  if (row.state === dayStates.partial && row.required > 0) {
    result.push(`${row.entered} of ${row.required} entered`)
  }

  if (row.ticketCount > 0) {
    result.push(`${row.ticketCount} run ${row.ticketCount === 1 ? 'ticket' : 'tickets'}`)
  }

  if (row.hasDirect) {
    result.push('Direct entry')
  }

  if ((row.oil ?? 0) < 0) {
    result.push('Negative oil: check the gauges')
  }

  return result
}

/** The batteries for one day: how far each has been entered and what it made. A battery opens its sheet. */
export function GaugingPage() {
  const navigate = useNavigate()
  const search = parseGaugingSearch(useSearch({ strict: false }) as Record<string, unknown>)
  const today = todayIso()
  const date = search.date ?? today
  const batteries = useGaugingBatteries(date)
  const canSetup = usePermission('WellStrap.Setup')

  /** Shows another day, route or filter. Typing in the filter replaces the address, so Back does not step through letters. */
  function show(next: GaugingSearch, replace = false) {
    const clean = { ...next, date: next.date && next.date < today ? next.date : undefined }
    void navigate({ to: '/gauging', search: clean as never, replace })
  }

  // Left and right arrows move a day, unless the user is typing somewhere.
  useEffect(() => {
    function onKey(event: KeyboardEvent) {
      const target = event.target as HTMLElement | null
      if (event.altKey || event.ctrlKey || event.metaKey || (target && /^(INPUT|SELECT|TEXTAREA)$/.test(target.tagName))) {
        return
      }

      if (event.key === 'ArrowLeft') {
        show({ ...search, date: addDays(date, -1) })
      } else if (event.key === 'ArrowRight' && date < today) {
        show({ ...search, date: addDays(date, 1) })
      }
    }

    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  })

  const all = batteries.data ?? []
  const routes = [...new Map(all.filter((x) => x.routeId).map((x) => [x.routeId!, x.routeName ?? ''])).entries()].sort((a, b) =>
    a[1].localeCompare(b[1]),
  )
  const hasRoutes = routes.length > 0
  const text = search.filter?.trim().toLowerCase() ?? ''
  const shown = all.filter(
    (x) =>
      (!search.route || (search.route === 'none' ? x.routeId === null : x.routeId === search.route)) &&
      (text === '' || x.name.toLowerCase().includes(text)),
  )
  const count = (state: number) => shown.filter((x) => x.state === state).length

  // The server sends batteries by route and then name; a group starts where the route changes.
  const groups: { route: string; rows: BatteryDay[] }[] = []
  for (const row of shown) {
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
      <p className="mt-4 text-sm text-slate-600">
        Batteries for {date === today ? 'today' : 'one day'}: {longDayText(date)}. Open a battery to enter its readings.
      </p>

      <div className="my-4 flex flex-wrap items-end gap-3">
        <Button variant="outline" aria-label="Previous day" onClick={() => show({ ...search, date: addDays(date, -1) })}>
          ←
        </Button>
        <div>
          <Label htmlFor="gauging-date">Date</Label>
          <Input
            id="gauging-date"
            type="date"
            max={today}
            value={date}
            onChange={(e) => e.target.value && show({ ...search, date: e.target.value })}
            className="w-44"
          />
        </div>
        <Button variant="outline" aria-label="Next day" disabled={date >= today} onClick={() => show({ ...search, date: addDays(date, 1) })}>
          →
        </Button>
        {date !== today && (
          <Button variant="outline" onClick={() => show({ ...search, date: undefined })}>
            Today
          </Button>
        )}
        {hasRoutes && (
          <div>
            <Label htmlFor="gauging-route">Route</Label>
            <Select id="gauging-route" value={search.route ?? ''} onChange={(e) => show({ ...search, route: e.target.value || undefined })}>
              <option value="">All routes</option>
              {routes.map(([id, name]) => (
                <option key={id} value={id}>
                  {name}
                </option>
              ))}
              {all.some((x) => x.routeId === null) && <option value="none">No route</option>}
            </Select>
          </div>
        )}
        <div>
          <Label htmlFor="gauging-filter">Find a battery</Label>
          <Input
            id="gauging-filter"
            placeholder="Name"
            value={search.filter ?? ''}
            onChange={(e) => show({ ...search, filter: e.target.value || undefined }, true)}
          />
        </div>
        {shown.length > 0 && (
          <p className="ml-auto text-sm text-slate-600">
            {count(dayStates.done)} of {shown.length} done · {count(dayStates.partial)} started · {count(dayStates.notStarted)} not started
          </p>
        )}
      </div>

      <ErrorMessage error={batteries.error} />
      {batteries.isPending && <p role="status" className="text-sm text-slate-500">Loading batteries…</p>}
      {batteries.data && all.length === 0 && (
        <p className="text-sm text-slate-600">
          There are no active batteries.{' '}
          {canSetup && (
            <Link to="/setup/batteries" className="text-brand-700 underline">
              Add batteries in Setup
            </Link>
          )}
        </p>
      )}
      {all.length > 0 && shown.length === 0 && <p className="text-sm text-slate-600">No battery matches.</p>}

      {shown.length > 0 && (
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>Battery</TableHead>
              <TableHead>Entries</TableHead>
              <TableHead className="text-right">Oil (bbl)</TableHead>
              <TableHead className="text-right">Water (bbl)</TableHead>
              <TableHead className="text-right">Gas (MCF)</TableHead>
              <TableHead>Notes</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {groups.map((group) => (
              <Fragment key={group.route}>
                {hasRoutes && (
                  <TableRow>
                    <th colSpan={6} scope="colgroup" className="bg-slate-50 px-4 pt-3 pb-1 text-left text-xs font-bold tracking-wide text-slate-600 uppercase">
                      {group.route}
                    </th>
                  </TableRow>
                )}
                {group.rows.map((row) => (
                  <TableRow key={row.id}>
                    <TableCell className="font-medium">
                      <Link
                        to="/gauging/$batteryId/$date"
                        params={{ batteryId: row.id, date }}
                        className="text-brand-700 underline-offset-2 hover:underline"
                      >
                        {row.name}
                      </Link>
                    </TableCell>
                    <TableCell>
                      <span className={`inline-flex rounded-full px-2.5 py-0.5 text-xs font-semibold ${stateClasses[row.state]}`}>
                        {stateLabels[row.state]}
                      </span>
                    </TableCell>
                    <TableCell className="text-right tabular-nums">
                      <Figure value={row.oil} estimated={row.isOilEstimated} />
                    </TableCell>
                    <TableCell className="text-right tabular-nums">
                      <Figure value={row.water} estimated={row.isWaterEstimated} />
                    </TableCell>
                    <TableCell className="text-right tabular-nums">
                      <Figure value={row.gas} estimated={row.isGasEstimated} gas />
                    </TableCell>
                    <TableCell className="text-slate-600">
                      {notes(row).join(' · ')}
                      {row.isClosed && row.closedThrough && (
                        <span className="ml-2 inline-flex rounded-full bg-indigo-100 px-2.5 py-0.5 text-xs font-semibold text-indigo-800">
                          Closed through {dayText(row.closedThrough)}
                        </span>
                      )}
                    </TableCell>
                  </TableRow>
                ))}
              </Fragment>
            ))}
          </TableBody>
        </Table>
      )}
      {shown.some((x) => x.isOilEstimated || x.isWaterEstimated || x.isGasEstimated) && (
        <p className="mt-3 text-xs text-slate-500">
          &quot;est.&quot; marks a figure that rests on an estimate across days that were not entered.
        </p>
      )}
    </div>
  )
}
