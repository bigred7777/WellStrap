import { Link, useNavigate, useSearch } from '@tanstack/react-router'
import { Button } from '@/components/ui/button'
import { ErrorMessage } from '@/components/ui/error-message'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Select } from '@/components/ui/select'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { listKinds, useLeases, useListItems } from '@/features/setup/api'
import { categoryLabels, eventsPageSize, eventViews, useEventList, type EventCategory, type EventListQuery, type EventView } from '@/features/wells/events/api'
import { downFor, formatHours, formatTime } from '@/features/wells/events/format'
import { formatDate } from '@/features/wells/format'
import { parseEventsSearch, toEventsSearch } from './search'

interface Option {
  id: string
  name: string
}

function Filter({ id, label, value, options, onChange }: { id: string; label: string; value: string | undefined; options: Option[]; onChange: (value: string | undefined) => void }) {
  return (
    <div className="w-40">
      <Label htmlFor={id}>{label}</Label>
      <Select id={id} value={value ?? ''} onChange={(e) => onChange(e.target.value || undefined)}>
        <option value="">Any</option>
        {options.map((x) => (
          <option key={x.id} value={x.id}>
            {x.name}
          </option>
        ))}
      </Select>
    </div>
  )
}

const empty: Record<EventView, string> = { 0: 'No wells are down.', 1: 'Nothing is open.', 2: 'No events match.' }

/** The wells that are down now, and what has happened to the wells the user can see. */
export function EventsPage() {
  const navigate = useNavigate()
  const query = parseEventsSearch(useSearch({ strict: false }) as Record<string, unknown>)
  const list = useEventList(query)
  const reasons = useListItems(listKinds.eventReason).data ?? []
  const routes = useListItems(listKinds.route).data ?? []
  const leases = useLeases().data ?? []
  const all = query.view === eventViews.all

  // Whatever changes what is listed starts again from the first page.
  const change = (next: Partial<EventListQuery>) => void navigate({ to: '/events', search: toEventsSearch({ ...query, page: 0, ...next }) as never })

  const data = list.data
  const views: [EventView, string][] = [
    [eventViews.downNow, data ? `Down now · ${data.downNowCount}` : 'Down now'],
    [eventViews.open, data ? `Open · ${data.openCount}` : 'Open'],
    [eventViews.all, 'All'],
  ]
  const first = query.page * eventsPageSize + 1
  const last = data ? Math.min(first + data.items.length - 1, data.totalCount) : 0

  return (
    <div className="space-y-4">
      <div>
        <h1 className="text-2xl font-semibold">Events</h1>
        <p className="mt-1 text-sm text-slate-600">Wells that are down, and what has happened to the wells you can see.</p>
      </div>

      <div className="flex flex-wrap items-end gap-3">
        <div className="inline-flex overflow-hidden rounded-md border border-slate-300" role="group" aria-label="Which events">
          {views.map(([view, label]) => (
            <button
              key={view}
              type="button"
              aria-pressed={view === query.view}
              onClick={() => change({ view, from: undefined, to: undefined })}
              className={`px-3 py-1.5 text-sm font-medium ${view === query.view ? 'bg-slate-900 text-white' : 'bg-white text-slate-600 hover:bg-slate-50'}`}
            >
              {label}
            </button>
          ))}
        </div>
        <div className="ml-auto flex flex-wrap items-end gap-3">
          {all && (
            <>
              <div className="w-40">
                <Label htmlFor="events-from">From</Label>
                <Input id="events-from" type="date" value={query.from ?? ''} onChange={(e) => change({ from: e.target.value || undefined })} />
              </div>
              <div className="w-40">
                <Label htmlFor="events-to">To</Label>
                <Input id="events-to" type="date" value={query.to ?? ''} onChange={(e) => change({ to: e.target.value || undefined })} />
              </div>
            </>
          )}
          <Filter
            id="events-category"
            label="Category"
            value={query.category === undefined ? undefined : String(query.category)}
            options={Object.entries(categoryLabels).map(([id, name]) => ({ id, name }))}
            onChange={(value) => change({ category: value === undefined ? undefined : (Number(value) as EventCategory) })}
          />
          <Filter id="events-reason" label="Reason" value={query.reasonId} options={reasons} onChange={(reasonId) => change({ reasonId })} />
          <Filter id="events-lease" label="Lease" value={query.leaseId} options={leases} onChange={(leaseId) => change({ leaseId })} />
          <Filter id="events-route" label="Route" value={query.routeId} options={routes} onChange={(routeId) => change({ routeId })} />
        </div>
      </div>

      <ErrorMessage error={list.error} />
      {list.isPending && <p role="status" className="text-sm text-slate-500">Loading events…</p>}

      {data && data.items.length === 0 && <p className="text-sm text-slate-600">{empty[query.view]}</p>}

      {data && data.items.length > 0 && (
        <div className="rounded-xl border border-slate-200 bg-white p-2">
          <Table>
            <TableHeader>
              <TableRow>
                {all && <TableHead>Date</TableHead>}
                <TableHead>Well</TableHead>
                <TableHead>Summary</TableHead>
                <TableHead>Category</TableHead>
                <TableHead>Reason</TableHead>
                <TableHead>Status</TableHead>
                <TableHead>Down from</TableHead>
                {all ? (
                  <>
                    <TableHead>Back on</TableHead>
                    <TableHead className="text-right">Hours down</TableHead>
                  </>
                ) : (
                  <TableHead className="text-right">Down for</TableHead>
                )}
                <TableHead>Route</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {data.items.map((x) => (
                <TableRow key={x.id}>
                  {all && <TableCell className="whitespace-nowrap">{formatDate(x.date)}</TableCell>}
                  <TableCell>
                    <Link to="/wells/$wellId/events" params={{ wellId: x.wellId }} className="text-brand-700 hover:underline">
                      {x.wellName}
                    </Link>
                  </TableCell>
                  <TableCell>
                    <Link to="/wells/$wellId/events/$eventId" params={{ wellId: x.wellId, eventId: x.id }} className="text-brand-700 hover:underline">
                      {x.summary}
                    </Link>
                  </TableCell>
                  <TableCell>{categoryLabels[x.category]}</TableCell>
                  <TableCell>{x.reasonName ?? ''}</TableCell>
                  <TableCell>{x.statusName ?? ''}</TableCell>
                  <TableCell className="whitespace-nowrap">{formatTime(x.downFrom)}</TableCell>
                  {all ? (
                    <>
                      <TableCell className="whitespace-nowrap">
                        {x.isDown ? <span className="rounded-full bg-red-100 px-2 py-0.5 text-xs font-semibold text-red-800">Down</span> : formatTime(x.backOn)}
                      </TableCell>
                      <TableCell className="text-right tabular-nums">{formatHours(x.hoursDown)}</TableCell>
                    </>
                  ) : (
                    <TableCell className="whitespace-nowrap text-right tabular-nums">{x.isDown ? downFor(x.hoursDown) : ''}</TableCell>
                  )}
                  <TableCell>{x.routeName ?? ''}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </div>
      )}

      {data && data.totalCount > eventsPageSize && (
        <div className="flex items-center gap-3 text-sm text-slate-600">
          <span>
            {first} to {last} of {data.totalCount}
          </span>
          <Button variant="outline" size="sm" disabled={query.page === 0} onClick={() => change({ page: query.page - 1 })}>
            Previous
          </Button>
          <Button variant="outline" size="sm" disabled={last >= data.totalCount} onClick={() => change({ page: query.page + 1 })}>
            Next
          </Button>
        </div>
      )}
    </div>
  )
}
