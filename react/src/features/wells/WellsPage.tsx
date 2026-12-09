import { Link, useNavigate, useSearch } from '@tanstack/react-router'
import { useEffect, useState } from 'react'
import { Button } from '@/components/ui/button'
import { ErrorMessage } from '@/components/ui/error-message'
import { Input } from '@/components/ui/input'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { usePermission } from '@/lib/permissions'
import { terms } from '@/lib/terms'
import { useWells, wellsPageSize, type SortField, type WellQuery } from './api'
import { formatApiNumber, wellName } from './format'
import { hasFilters, nextSort, parseWellSearch } from './search'
import { StatusBadge } from './StatusBadge'
import { WellFilters } from './WellFilters'
import { AccessNote } from '@/features/access/AccessNote'

/** How long typing must pause before the list is asked for again. */
const searchDelayMs = 300

function SortHeading({ field, label, sort, onSort }: { field: SortField; label: string; sort: string | undefined; onSort: (field: SortField) => void }) {
  const active = sort === field || sort === `${field} desc`
  const descending = sort === `${field} desc`
  return (
    <TableHead aria-sort={active ? (descending ? 'descending' : 'ascending') : undefined}>
      <button type="button" className="inline-flex items-center gap-1 font-medium hover:text-slate-900" onClick={() => onSort(field)}>
        {label}
        <span aria-hidden="true" className="text-xs">
          {active ? (descending ? '▼' : '▲') : ''}
        </span>
      </button>
    </TableHead>
  )
}

/** The tenant's wells, one row each. What is shown is held in the address, so it can be bookmarked and survives Back. */
export function WellsPage() {
  const canEdit = usePermission('WellStrap.Wells.Edit')
  const navigate = useNavigate()
  const query = parseWellSearch(useSearch({ strict: false }) as Record<string, unknown>)

  const [searchText, setSearchText] = useState(query.filter ?? '')

  function show(next: WellQuery) {
    void navigate({ to: '/wells', search: next as never })
  }

  /** Any change to what is being looked for starts again from the first page. */
  function change(part: Partial<WellQuery>) {
    show({ ...query, ...part, page: undefined })
  }

  // The search box asks the server only once typing has paused.
  useEffect(() => {
    const wanted = searchText.trim() || undefined
    if (wanted === query.filter) {
      return
    }

    const timer = setTimeout(() => change({ filter: wanted }), searchDelayMs)
    return () => clearTimeout(timer)
    // Only typing restarts the wait.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [searchText])

  // Back and Forward change the address; the box follows it.
  useEffect(() => {
    setSearchText(query.filter ?? '')
  }, [query.filter])

  const wells = useWells(query)
  const page = query.page ?? 0
  const total = wells.data?.totalCount ?? 0
  const first = total === 0 ? 0 : page * wellsPageSize + 1
  // Counted from the rows actually shown, so a short last page reads correctly.
  const last = total === 0 ? 0 : first + (wells.data?.items.length ?? 0) - 1
  const filtered = hasFilters(query)

  return (
    <div>
      <div className="mb-6 flex items-center justify-between">
        <h1 className="text-2xl font-semibold">Wells</h1>
        {canEdit && (
          <Button asChild>
            <Link to="/wells/new">Add well</Link>
          </Button>
        )}
      </div>
      <AccessNote />

      <div role="search" className="mb-4 max-w-md">
        <Input
          aria-label="Search wells"
          placeholder="Search by lease, well number or API number"
          value={searchText}
          onChange={(e) => setSearchText(e.target.value)}
        />
      </div>

      <WellFilters query={query} onChange={change} />

      <div className="mb-4">
        <ErrorMessage error={wells.error} />
      </div>

      {wells.isPending && <p role="status" className="text-sm text-slate-500">Loading wells…</p>}

      {wells.data?.items.length === 0 &&
        (filtered ? (
          <div className="flex items-center gap-3 text-sm text-slate-600">
            <p>No wells match.</p>
            <Button
              variant="outline"
              size="sm"
              onClick={() => {
                setSearchText('')
                show({ sort: query.sort })
              }}
            >
              Clear filters
            </Button>
          </div>
        ) : (
          <p className="text-sm text-slate-600">No wells yet.</p>
        ))}

      {wells.data && wells.data.items.length > 0 && (
        <>
          <Table aria-busy={wells.isPlaceholderData}>
            <TableHeader>
              <TableRow>
                <SortHeading field="leaseName" label="Well" sort={query.sort ?? 'leaseName'} onSort={(f) => change({ sort: nextSort(query.sort ?? 'leaseName', f) })} />
                <SortHeading field="operatorName" label="Operator" sort={query.sort} onSort={(f) => change({ sort: nextSort(query.sort, f) })} />
                <SortHeading field="apiNumber" label="API number" sort={query.sort} onSort={(f) => change({ sort: nextSort(query.sort, f) })} />
                <SortHeading field="county" label="County" sort={query.sort} onSort={(f) => change({ sort: nextSort(query.sort, f) })} />
                <SortHeading field="statusName" label="Status" sort={query.sort} onSort={(f) => change({ sort: nextSort(query.sort, f) })} />
                <TableHead>Class</TableHead>
                <TableHead>Lift</TableHead>
                <TableHead>Battery</TableHead>
                <TableHead>Route</TableHead>
                <TableHead>Foreman</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {wells.data.items.map((well) => (
                <TableRow key={well.id}>
                  <TableCell className="font-medium">
                    <Link to="/wells/$wellId" params={{ wellId: well.id }} className="text-brand-700 hover:underline">
                      {wellName(well.leaseName, well.wellNumber)}
                    </Link>
                  </TableCell>
                  <TableCell>{well.operatorName}</TableCell>
                  <TableCell className="tabular-nums">{formatApiNumber(well.apiNumber)}</TableCell>
                  <TableCell>{[well.county, well.state].filter(Boolean).join(', ')}</TableCell>
                  <TableCell>
                    <span className="inline-flex items-center gap-1.5">
                      <StatusBadge code={well.statusCode} name={well.statusName} />
                      {well.completionCount > 1 && (
                        <span className="text-xs text-slate-500" title={`${well.completionCount} ${terms.completions.toLowerCase()}; the first is shown`}>
                          +{well.completionCount - 1}
                        </span>
                      )}
                    </span>
                  </TableCell>
                  <TableCell>{well.className}</TableCell>
                  <TableCell>{well.liftTypeName}</TableCell>
                  <TableCell>{well.batteryName}</TableCell>
                  <TableCell>{well.routeName}</TableCell>
                  <TableCell>{well.foremanName}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>

          <div className="mt-4 flex items-center justify-between text-sm text-slate-600">
            <span>
              Showing {first} to {last} of {total}
            </span>
            <div className="flex gap-2">
              <Button variant="outline" size="sm" disabled={page === 0} onClick={() => show({ ...query, page: page - 1 || undefined })}>
                Previous
              </Button>
              <Button variant="outline" size="sm" disabled={last >= total} onClick={() => show({ ...query, page: page + 1 })}>
                Next
              </Button>
            </div>
          </div>
        </>
      )}
    </div>
  )
}
