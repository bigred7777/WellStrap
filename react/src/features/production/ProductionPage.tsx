import { Link, useNavigate, useSearch } from '@tanstack/react-router'
import { Fragment } from 'react'
import { AccessNote } from '@/features/access/AccessNote'
import { Button } from '@/components/ui/button'
import { ErrorMessage } from '@/components/ui/error-message'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Select } from '@/components/ui/select'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { barrels, plain } from '@/features/gauging/format'
import { useProductionMonth, type BatteryMonthSummary } from './api'
import { addMonths, isMonth, monthLabel, parseProductionSearch, thisMonth, type ProductionSearch } from './month'
import { Badge } from './status'

/** What each battery made in a month, and whether every day could be shared among its wells. The month and route live in the address. */
export function ProductionPage() {
  const navigate = useNavigate()
  const search = parseProductionSearch(useSearch({ strict: false }) as Record<string, unknown>)
  const now = thisMonth()
  const month = search.month ?? now

  function show(next: ProductionSearch) {
    const clean = { ...next, month: next.month && next.month < now ? next.month : undefined }
    void navigate({ to: '/production', search: clean as never })
  }

  const query = useProductionMonth(month)
  const all = query.data?.batteries ?? []
  const routes = [...new Map(all.filter((x) => x.routeId).map((x) => [x.routeId!, x.routeName ?? ''])).entries()].sort((a, b) => a[1].localeCompare(b[1]))
  const shown = all.filter((x) => !search.route || (search.route === 'none' ? x.routeId === null : x.routeId === search.route))
  const hasRoutes = all.some((x) => x.routeId)
  const days = query.data?.days ?? 0

  // The server sends batteries by route and then name; a group starts where the route changes.
  const groups: { route: string; rows: BatteryMonthSummary[] }[] = []
  for (const row of shown) {
    const route = row.routeName ?? 'No route'
    if (groups.length === 0 || groups[groups.length - 1].route !== route) {
      groups.push({ route, rows: [] })
    }

    groups[groups.length - 1].rows.push(row)
  }

  const total = (pick: (row: BatteryMonthSummary) => number) => shown.reduce((sum, row) => sum + Math.round(pick(row) * 100), 0) / 100

  return (
    <div className="space-y-4">
      <div>
        <h1 className="text-2xl font-semibold">Production</h1>
        <p className="mt-1 text-sm text-slate-600">What each battery made in the month, and whether every day could be shared out among its wells.</p>
      </div>
      <AccessNote />

      <div className="flex flex-wrap items-end gap-3">
        <Button variant="outline" aria-label={`Previous month, ${monthLabel(addMonths(month, -1), 'short')}`} onClick={() => show({ ...search, month: addMonths(month, -1) })}>
          ← {monthLabel(addMonths(month, -1), 'short')}
        </Button>
        <div>
          <Label htmlFor="production-month">Month</Label>
          <Input
            id="production-month"
            type="month"
            max={now}
            value={month}
            onChange={(e) => isMonth(e.target.value) && show({ ...search, month: e.target.value })}
            className="w-44"
          />
        </div>
        <Button variant="outline" aria-label="Next month" disabled={month >= now} onClick={() => show({ ...search, month: addMonths(month, 1) })}>
          Next month →
        </Button>
        {routes.length > 0 && (
          <div>
            <Label htmlFor="production-route">Route</Label>
            <Select id="production-route" value={search.route ?? ''} onChange={(e) => show({ ...search, route: e.target.value || undefined })}>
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
        {query.data && (
          <p className="ml-auto text-sm text-slate-600">
            {monthLabel(month)}
            {month === now ? ' so far' : ''}: {days} {days === 1 ? 'day' : 'days'}
          </p>
        )}
      </div>

      <ErrorMessage error={query.error} />
      {query.isPending && <p role="status" className="text-sm text-slate-500">Loading production…</p>}
      {query.data && all.length === 0 && <p className="text-sm text-slate-600">There are no batteries yet.</p>}

      {shown.length > 0 && (
        <>
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Battery</TableHead>
                <TableHead className="text-right">Wells</TableHead>
                <TableHead className="text-right">Oil (bbl)</TableHead>
                <TableHead className="text-right">Water (bbl)</TableHead>
                <TableHead className="text-right">Gas (MCF)</TableHead>
                <TableHead className="text-right">Days gauged</TableHead>
                <TableHead>Allocation</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {groups.map((group) => (
                <Fragment key={group.route}>
                  {hasRoutes && (
                    <TableRow>
                      <th colSpan={7} scope="colgroup" className="bg-slate-50 px-4 pt-3 pb-1 text-left text-xs font-bold tracking-wide text-slate-600 uppercase">
                        {group.route}
                      </th>
                    </TableRow>
                  )}
                  {group.rows.map((row) => {
                    const gauged = row.daysGauged > 0
                    const dash = <span className="text-slate-400">—</span>
                    return (
                      <TableRow key={row.id}>
                        <TableCell className="font-medium">
                          <Link
                            to="/production/$batteryId/$month"
                            params={{ batteryId: row.id, month }}
                            className="text-brand-700 underline-offset-2 hover:underline"
                          >
                            {row.name}
                          </Link>
                        </TableCell>
                        <TableCell className="text-right tabular-nums">{row.wells}</TableCell>
                        <TableCell className="text-right tabular-nums">{gauged ? barrels(row.oil) : dash}</TableCell>
                        <TableCell className="text-right tabular-nums">{gauged ? barrels(row.water) : dash}</TableCell>
                        <TableCell className="text-right tabular-nums">{gauged ? plain(row.gas) : dash}</TableCell>
                        <TableCell className="text-right tabular-nums">
                          {row.daysGauged} of {days}
                        </TableCell>
                        <TableCell>
                          {!gauged ? (
                            <Badge tone="none">not gauged</Badge>
                          ) : row.daysNotAllocated > 0 ? (
                            <Badge tone="warn">
                              {row.daysNotAllocated} {row.daysNotAllocated === 1 ? 'day' : 'days'} not allocated
                            </Badge>
                          ) : (
                            <Badge tone="good">all days allocated</Badge>
                          )}
                        </TableCell>
                      </TableRow>
                    )
                  })}
                </Fragment>
              ))}
              <TableRow className="border-t-2 border-slate-300 font-semibold">
                <TableCell>All batteries</TableCell>
                <TableCell />
                <TableCell className="text-right tabular-nums">{barrels(total((x) => x.oil))}</TableCell>
                <TableCell className="text-right tabular-nums">{barrels(total((x) => x.water))}</TableCell>
                <TableCell className="text-right tabular-nums">{plain(total((x) => x.gas))}</TableCell>
                <TableCell />
                <TableCell />
              </TableRow>
            </TableBody>
          </Table>
          <p className="text-xs text-slate-500">
            A battery opens its month. &ldquo;Not allocated&rdquo; days are days the battery was gauged but its production could not be shared
            among its wells; the battery&apos;s month says why.
          </p>
        </>
      )}
    </div>
  )
}
