import { Link, useBlocker, useNavigate, useSearch } from '@tanstack/react-router'
import { Fragment, useMemo, useState } from 'react'
import { Button } from '@/components/ui/button'
import { ErrorMessage } from '@/components/ui/error-message'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Select } from '@/components/ui/select'
import { todayIso } from '@/features/wells/format'
import { ApiError } from '@/lib/api/client'
import { usePermission } from '@/lib/permissions'
import { enterMovesOn, LeaveDialog, SaveBar, SheetChangedDialog, useSaveKey } from './EntrySheetChrome'
import { barrels, dayText, Est, longDayText, plain } from './format'
import { GaugingViews } from './GaugingViews'
import {
  injectionProductLabels, injectionUnit, useInjectionSheet, useSaveInjectionSheet, type InjectionProduct, type InjectionSheet, type InjectionSheetRow,
} from './injectionApi'
import {
  injectionCells, injectionChangeCount, noInjectionEdits, readInjectionSheet, rowKey, savedInjectionCells, setInjectionCell, typedInjection,
  type InjectionCells, type InjectionEdits,
} from './injectionSheetState'
import { addDays } from './math'
import { parseGaugingSearch, type GaugingSearch } from './search'
import { Cell, Hint, rowClass, tdClass, thClass } from './SheetRows'
import type { Problem } from './sheetState'

const volumeText = (value: number, product: InjectionProduct) =>
  `${injectionUnit(product) === 'MCF' ? plain(value) : barrels(value)} ${injectionUnit(product)}`

/** Every injection meter for one day, by route: yesterday's reading beside today's. The day, route and filter live in the address. */
export function InjectionSheetPage() {
  const navigate = useNavigate()
  const search = parseGaugingSearch(useSearch({ strict: false }) as Record<string, unknown>)
  const today = todayIso()
  const date = search.date ?? today

  /** Shows another day, route or filter. Typing in the filter replaces the address, so Back does not step through letters. */
  function show(next: GaugingSearch, replace = false) {
    const clean = { ...next, date: next.date && next.date < today ? next.date : undefined }
    void navigate({ to: '/gauging/injection', search: clean as never, replace })
  }

  const sheet = useInjectionSheet(date)

  return (
    <div className="space-y-4">
      <div>
        <h1 className="text-2xl font-semibold">Gauging</h1>
        <GaugingViews />
        <p className="mt-4 text-sm text-slate-600">
          Injection readings for {date === today ? 'today' : 'one day'}: {longDayText(date)}.
        </p>
      </div>

      <div className="flex flex-wrap items-end gap-3">
        <Button variant="outline" aria-label="Previous day" onClick={() => show({ ...search, date: addDays(date, -1) })}>
          ←
        </Button>
        <div>
          <Label htmlFor="injection-date">Date</Label>
          <Input
            id="injection-date"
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
        {sheet.data && <Filters rows={sheet.data.rows} search={search} show={show} />}
      </div>

      <ErrorMessage error={sheet.error} />
      {sheet.isPending && <p role="status" className="text-sm text-slate-500">Loading the sheet…</p>}
      {/* A different day is a different sheet: nothing typed carries over. */}
      {sheet.data && (
        <SheetForm key={date} sheet={sheet.data} search={search} reload={() => sheet.refetch()} isReloading={sheet.isFetching} />
      )}
    </div>
  )
}

function Filters({ rows, search, show }: { rows: InjectionSheetRow[]; search: GaugingSearch; show: (next: GaugingSearch, replace?: boolean) => void }) {
  const routes = [...new Map(rows.filter((x) => x.routeId).map((x) => [x.routeId!, x.routeName ?? ''])).entries()].sort((a, b) => a[1].localeCompare(b[1]))
  return (
    <>
      {routes.length > 0 && (
        <div>
          <Label htmlFor="injection-route">Route</Label>
          <Select id="injection-route" value={search.route ?? ''} onChange={(e) => show({ ...search, route: e.target.value || undefined })}>
            <option value="">All routes</option>
            {routes.map(([id, name]) => (
              <option key={id} value={id}>
                {name}
              </option>
            ))}
            {rows.some((x) => x.routeId === null) && <option value="none">No route</option>}
          </Select>
        </div>
      )}
      <div>
        <Label htmlFor="injection-filter">Find a well</Label>
        <Input
          id="injection-filter"
          placeholder="Name"
          value={search.filter ?? ''}
          onChange={(e) => show({ ...search, filter: e.target.value || undefined }, true)}
        />
      </div>
    </>
  )
}

const problemOf = (problems: Problem[], row: string, field: keyof InjectionCells) => problems.find((x) => x.row === row && x.field === field)?.message

interface FormProps {
  sheet: InjectionSheet
  search: GaugingSearch
  reload: () => Promise<unknown>
  isReloading: boolean
}

function SheetForm({ sheet, search, reload, isReloading }: FormProps) {
  const { date } = sheet
  const [edits, setEdits] = useState<InjectionEdits>(noInjectionEdits)
  const [saved, setSaved] = useState(false)
  const save = useSaveInjectionSheet(date)

  const canOpenWells = usePermission('WellStrap.Wells')
  const { input, problems } = useMemo(() => readInjectionSheet(sheet, edits), [sheet, edits])
  const changed = injectionChangeCount(edits)
  const dirty = changed > 0
  const canSave = sheet.canEnter && dirty && problems.length === 0 && !save.isPending
  const sheetChanged = save.error instanceof ApiError && save.error.code === 'WellStrap:Gauging:SheetChanged'
  const what = `The injection sheet for ${dayText(date)}`

  // Leaving with something typed asks first. Choosing a route or typing in the filter is not leaving; another day is.
  const blocker = useBlocker({
    shouldBlockFn: ({ current, next }) =>
      dirty && (current.pathname !== next.pathname || (current.search as GaugingSearch).date !== (next.search as GaugingSearch).date),
    enableBeforeUnload: () => dirty,
    withResolver: true,
  })

  function change(next: InjectionEdits) {
    setEdits(next)
    setSaved(false)
    if (save.error && !sheetChanged) {
      save.reset()
    }
  }

  function runSave(then?: () => void) {
    save.mutate(input, {
      onSuccess: () => {
        setEdits(noInjectionEdits)
        setSaved(true)
        then?.()
      },
    })
  }

  useSaveKey(canSave, () => runSave())

  const text = search.filter?.trim().toLowerCase() ?? ''
  const shown = sheet.rows.filter(
    (x) =>
      (!search.route || (search.route === 'none' ? x.routeId === null : x.routeId === search.route)) &&
      (text === '' || x.name.toLowerCase().includes(text)),
  )
  const hasRoutes = sheet.rows.some((x) => x.routeId)
  const read = shown.filter((x) => injectionCells(x, edits).reading.trim() !== '').length

  // The server sends meters by route and then well; a group starts where the route changes.
  const groups: { route: string; rows: InjectionSheetRow[] }[] = []
  for (const row of shown) {
    const route = row.routeName ?? 'No route'
    if (groups.length === 0 || groups[groups.length - 1].route !== route) {
      groups.push({ route, rows: [] })
    }

    groups[groups.length - 1].rows.push(row)
  }

  return (
    <>
      {sheet.rows.length === 0 && <p className="text-sm text-slate-600">No active injection well on this day.</p>}
      {sheet.rows.length > 0 && shown.length === 0 && <p className="text-sm text-slate-600">No well matches.</p>}
      {!sheet.canEnter && sheet.rows.length > 0 && (
        <p role="status" className="rounded-md border border-slate-200 bg-slate-50 px-3 py-2 text-sm text-slate-700">
          You can read this sheet but not change it.
        </p>
      )}

      {shown.length > 0 && (
        <section aria-label="Injection readings" className="rounded-xl border border-slate-200 bg-white p-6" onKeyDown={enterMovesOn}>
          <p className="mb-2 text-sm text-slate-600">
            {read} of {shown.length} read
          </p>
          <div className="overflow-x-auto">
            <table className="w-full text-sm max-md:block">
              <thead className="max-md:hidden">
                <tr className="border-b border-slate-200">
                  {['Well', 'Injecting', 'Last reading', "Today's reading", 'Adjustment', 'Volume', 'Tbg psi', 'Csg psi', 'Comment'].map((x) => (
                    <th key={x} className={thClass}>
                      {x}
                    </th>
                  ))}
                </tr>
              </thead>
              <tbody className="max-md:block">
                {groups.map((group) => (
                  <Fragment key={group.route}>
                    {hasRoutes && (
                      <tr>
                        <th colSpan={9} scope="colgroup" className="bg-slate-50 px-2 pt-3 pb-1 text-left text-xs font-bold tracking-wide text-slate-600 uppercase">
                          {group.route}
                        </th>
                      </tr>
                    )}
                    {group.rows.map((row) => (
                      <MeterRow key={rowKey(row)} row={row} date={date} edits={edits} problems={problems} onChange={change} />
                    ))}
                  </Fragment>
                ))}
              </tbody>
            </table>
          </div>
          {sheet.canEnter && (
            <p className="mt-3 text-xs text-slate-500">
              A well&apos;s first reading starts its meter and counts for nothing but its adjustment. Empty a reading to remove it.
              {canOpenWells && ' To add another product to a well, use the Injection tab on the well.'}
            </p>
          )}
        </section>
      )}

      {sheet.canEnter && sheet.rows.length > 0 && (
        <SaveBar
          changed={changed}
          noun="reading"
          problemCount={problems.length}
          savedText={saved ? (date < todayIso() ? 'Saved. Later days that measure from this one were worked out again.' : 'Saved.') : null}
          canSave={canSave}
          error={sheetChanged ? null : save.error}
          onDiscard={() => change(noInjectionEdits)}
          onSave={() => runSave()}
        />
      )}

      {sheetChanged && (
        <SheetChangedDialog what={`the injection sheet for ${dayText(date)}`} isReloading={isReloading} onReload={() => void reload().then(() => save.reset())} />
      )}

      {blocker.status === 'blocked' && !sheetChanged && (
        <LeaveDialog
          what={what}
          changed={changed}
          canSave={canSave}
          error={save.error}
          onLeave={() => blocker.proceed()}
          onStay={() => blocker.reset()}
          onSaveAndGo={() => runSave(() => blocker.proceed())}
        />
      )}
    </>
  )
}

interface RowProps {
  row: InjectionSheetRow
  date: string
  edits: InjectionEdits
  problems: Problem[]
  onChange: (next: InjectionEdits) => void
}

function MeterRow({ row, date, edits, problems, onChange }: RowProps) {
  const canOpenWells = usePermission('WellStrap.Wells')
  const key = rowKey(row)
  const saved = savedInjectionCells(row)
  const cells = injectionCells(row, edits)
  const touched = edits[key] != null
  const label = `${row.name} ${injectionProductLabels[row.product]}`

  function cell(name: keyof InjectionCells, what: string, heading: string, options: { numeric?: boolean; width?: string; under?: string } = {}) {
    const problem = problemOf(problems, key, name)
    return (
      <td className={tdClass} data-label={heading}>
        <div className={options.width ?? 'w-24'}>
          <Cell
            label={`${label} ${what}`}
            value={cells[name]}
            changed={cells[name] !== saved[name]}
            problem={problem}
            numeric={options.numeric ?? true}
            readOnly={!row.canChange}
            maxLength={name === 'comments' ? 2000 : undefined}
            onChange={(value) => onChange(setInjectionCell(edits, row, name, value))}
          />
          {problem ? <Hint bad>{problem}</Hint> : options.under && <Hint>{options.under}</Hint>}
        </div>
      </td>
    )
  }

  // While a row is being typed its volume is worked out here; otherwise it is the server's.
  const live = touched ? typedInjection(row, cells, date) : null
  const volume = touched ? (live?.volume ?? null) : row.volume
  const estimated = touched ? (live?.days ?? 1) > 1 : row.isEstimated
  const removing = touched && row.reading !== null && cells.reading.trim() === ''

  return (
    <tr className={rowClass}>
      <th scope="row" className="px-2 py-2 text-left align-top font-medium max-md:block max-md:px-0">
        {canOpenWells ? (
          <Link to="/wells/$wellId/injection" params={{ wellId: row.wellId }} className="text-brand-700 underline-offset-2 hover:underline">
            {row.name}
          </Link>
        ) : (
          row.name
        )}
        {row.closedThrough && (
          <span className="mt-1 block w-fit rounded-full bg-indigo-100 px-2 py-0.5 text-xs font-semibold text-indigo-800">
            Closed through {dayText(row.closedThrough)}
          </span>
        )}
      </th>
      <td className={tdClass} data-label="Injecting">
        <span className="block pt-2">{injectionProductLabels[row.product]}</span>
      </td>
      <td className={`${tdClass} whitespace-nowrap text-slate-600 tabular-nums`} data-label="Last reading">
        <span className="block pt-2">
          {row.lastDate === null || row.lastReading === null ? <span className="text-slate-400">none</span> : `${plain(row.lastReading)} on ${dayText(row.lastDate)}`}
        </span>
      </td>
      {cell('reading', 'reading', "Today's reading", { width: 'w-32', under: removing ? 'This reading will be removed.' : undefined })}
      {cell('adjustment', 'adjustment', 'Adjustment')}
      <td className={`${tdClass} whitespace-nowrap tabular-nums`} data-label="Volume">
        <div className="pt-2">
          {volume === null ? (
            <span className="text-slate-400">—</span>
          ) : (
            <>
              <span className={volume < 0 ? 'font-semibold text-red-700' : undefined}>{volumeText(volume, row.product)}</span>
              {estimated && <Est />}
              {live && live.days > 1 && (
                <Hint>
                  {volumeText(live.total, row.product)} over {live.days} days
                </Hint>
              )}
              {volume < 0 && <Hint bad>New meter? Put the old meter&apos;s last reading in Adjustment.</Hint>}
            </>
          )}
        </div>
      </td>
      {cell('tubing', 'tubing psi', 'Tbg psi', { width: 'w-20' })}
      {cell('casing', 'casing psi', 'Csg psi', { width: 'w-20' })}
      {cell('comments', 'comment', 'Comment', { numeric: false, width: 'w-48' })}
    </tr>
  )
}
