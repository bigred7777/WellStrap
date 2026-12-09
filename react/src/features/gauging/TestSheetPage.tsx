import { Link, useBlocker, useNavigate, useParams } from '@tanstack/react-router'
import { useMemo, useState } from 'react'
import { Button } from '@/components/ui/button'
import { ErrorMessage } from '@/components/ui/error-message'
import { formatDate, todayIso } from '@/features/wells/format'
import { ApiError } from '@/lib/api/client'
import { usePermission } from '@/lib/permissions'
import { DayNav, enterMovesOn, LeaveDialog, SaveBar, SheetChangedDialog, useSaveKey } from './EntrySheetChrome'
import { barrels, dayText, longDayText, plain } from './format'
import { isIsoDate } from './search'
import { Cell, Hint, rowClass, tdClass, thClass } from './SheetRows'
import type { Problem } from './sheetState'
import {
  clearTestRow, noTestEdits, readTestSheet, savedTestCells, setTestCell, testCells, testChangeCount, typedRates, type TestCells, type TestEdits,
} from './testSheetState'
import { useSaveTestSheet, useTestSheet, type TestSheet, type TestSheetRow } from './testsApi'

/** The test sheet of one battery and day, from the address. */
export function TestSheetPage() {
  const params = useParams({ strict: false }) as { batteryId: string; date: string }
  const today = todayIso()
  if (!isIsoDate(params.date) || params.date > today) {
    return (
      <div>
        <BackLink />
        <p className="mt-4 text-sm text-slate-700">
          {isIsoDate(params.date) ? 'A day after today has no tests yet.' : 'That is not a date.'}{' '}
          <Link to="/gauging/tests/$batteryId/$date" params={{ batteryId: params.batteryId, date: today }} className="text-brand-700 underline">
            Open today&apos;s sheet
          </Link>
        </p>
      </div>
    )
  }

  // A different battery or day is a different sheet: nothing typed carries over.
  return <SheetFor key={`${params.batteryId}/${params.date}`} batteryId={params.batteryId} date={params.date} />
}

function BackLink() {
  return (
    <Link to="/gauging/tests" className="text-sm text-brand-700 underline-offset-2 hover:underline">
      ← Well tests
    </Link>
  )
}

function SheetFor({ batteryId, date }: { batteryId: string; date: string }) {
  const sheet = useTestSheet(batteryId, date)
  if (!sheet.data) {
    return (
      <div>
        <BackLink />
        <div className="mt-4">
          <ErrorMessage error={sheet.error} />
          {sheet.isPending && <p role="status" className="text-sm text-slate-500">Loading the sheet…</p>}
        </div>
      </div>
    )
  }

  return <SheetForm sheet={sheet.data} reload={() => sheet.refetch()} isReloading={sheet.isFetching} />
}

const problemOf = (problems: Problem[], row: string, field: keyof TestCells) => problems.find((x) => x.row === row && x.field === field)?.message

function SheetForm({ sheet, reload, isReloading }: { sheet: TestSheet; reload: () => Promise<unknown>; isReloading: boolean }) {
  const navigate = useNavigate()
  const { batteryId, date } = sheet
  const [edits, setEdits] = useState<TestEdits>(noTestEdits)
  const [saved, setSaved] = useState(false)
  const save = useSaveTestSheet(batteryId, date)

  const { input, problems } = useMemo(() => readTestSheet(sheet, edits), [sheet, edits])
  const changed = testChangeCount(edits)
  const dirty = changed > 0
  const canChange = sheet.canChange
  const canSave = canChange && dirty && problems.length === 0 && !save.isPending
  const sheetChanged = save.error instanceof ApiError && save.error.code === 'WellStrap:Gauging:SheetChanged'
  const what = `${sheet.batteryName} well tests for ${dayText(date)}`

  // Leaving with something typed asks first, whether by a link, the day buttons, Back or closing the tab.
  const blocker = useBlocker({ shouldBlockFn: () => dirty, enableBeforeUnload: () => dirty, withResolver: true })

  function change(next: TestEdits) {
    setEdits(next)
    setSaved(false)
    if (save.error && !sheetChanged) {
      save.reset()
    }
  }

  function runSave(then?: () => void) {
    save.mutate(input, {
      onSuccess: () => {
        setEdits(noTestEdits)
        setSaved(true)
        then?.()
      },
    })
  }

  useSaveKey(canSave, () => runSave())

  const go = (to: string) => void navigate({ to: '/gauging/tests/$batteryId/$date', params: { batteryId, date: to } })
  const wells = sheet.rows.length === 1 ? '1 well' : `${sheet.rows.length} wells`

  return (
    <div className="space-y-4">
      <div>
        <BackLink />
        <div className="mt-2 flex flex-wrap items-end justify-between gap-3">
          <div>
            <h1 className="text-2xl font-semibold">{sheet.batteryName} · well tests</h1>
            <p className="text-sm text-slate-600">{[longDayText(date), sheet.routeName, wells].filter(Boolean).join(' · ')}</p>
          </div>
          <div className="flex flex-wrap items-end gap-2">
            <DayNav date={date} onGo={go} />
            <Button asChild variant="outline">
              <Link to="/gauging/$batteryId/$date" params={{ batteryId, date }}>
                Tank gauges
              </Link>
            </Button>
          </div>
        </div>
      </div>

      {sheet.isClosed && (
        <p role="status" className="rounded-md border border-indigo-200 bg-indigo-50 px-3 py-2 text-sm text-indigo-900">
          <strong>Closed.</strong> {sheet.batteryName} is closed through {sheet.closedThrough ? formatDate(sheet.closedThrough) : 'this day'}.{' '}
          {canChange ? 'You may still change this day.' : 'This day can be read but not changed.'}
        </p>
      )}
      {!sheet.isClosed && !canChange && (
        <p role="status" className="rounded-md border border-slate-200 bg-slate-50 px-3 py-2 text-sm text-slate-700">
          You can read this sheet but not change it.
        </p>
      )}

      <section aria-label="Well tests" className="rounded-xl border border-slate-200 bg-white p-6" onKeyDown={enterMovesOn}>
        {sheet.rows.length === 0 ? (
          <p className="text-sm text-slate-600">No active producing well flowed to this battery on this day.</p>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-sm max-md:block">
              <thead className="max-md:hidden">
                <tr className="border-b border-slate-200">
                  {['Well', 'Last test', 'Hours', 'Oil', 'Water', 'Gas', 'Gas injected', 'Tbg psi', 'Csg psi', 'Line psi', 'Choke', 'SPM', 'Stroke', 'Alloc.', 'Comment', ''].map(
                    (x, i) => (
                      <th key={i} className={thClass}>
                        {x}
                      </th>
                    ),
                  )}
                </tr>
              </thead>
              <tbody className="max-md:block">
                {sheet.rows.map((row) => (
                  <TestRow key={row.completionId} row={row} edits={edits} problems={problems} canChange={canChange} onChange={change} />
                ))}
              </tbody>
            </table>
          </div>
        )}
        {sheet.rows.length > 0 && canChange && (
          <p className="mt-3 text-xs text-slate-500">
            Leave <strong>Hours</strong> empty and type the rates the test gave. Or type the hours the test ran and what was measured: the
            daily rates are worked out and shown under each cell. Last test reads oil / water / gas per day. Untick <strong>Alloc.</strong>{' '}
            to keep a test on record without using it to share out the battery&apos;s production.
          </p>
        )}
      </section>

      {canChange && (
        <SaveBar
          changed={changed}
          noun="test"
          problemCount={problems.length}
          savedText={saved ? 'Saved.' : null}
          canSave={canSave}
          error={sheetChanged ? null : save.error}
          onDiscard={() => change(noTestEdits)}
          onSave={() => runSave()}
        />
      )}

      {sheetChanged && <SheetChangedDialog what={what} isReloading={isReloading} onReload={() => void reload().then(() => save.reset())} />}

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
    </div>
  )
}

interface RowProps {
  row: TestSheetRow
  edits: TestEdits
  problems: Problem[]
  canChange: boolean
  onChange: (next: TestEdits) => void
}

function TestRow({ row, edits, problems, canChange, onChange }: RowProps) {
  const canOpenWells = usePermission('WellStrap.Wells')
  const saved = savedTestCells(row)
  const cells = testCells(row, edits)
  const byVolume = cells.hours.trim() !== ''
  const rates = typedRates(cells)
  const touched = edits[row.completionId] != null
  const anything = Object.entries(cells).some(([name, value]) => name !== 'useForAllocation' && value.trim() !== '')
  const removing = touched && row.test != null && !anything

  /** One cell of the row, with what is worth saying under it. */
  function cell(name: keyof TestCells, label: string, heading: string, options: { numeric?: boolean; under?: string; width?: string } = {}) {
    const problem = problemOf(problems, row.completionId, name)
    return (
      <td className={tdClass} data-label={heading}>
        <div className={options.width ?? 'w-16'}>
          <Cell
            label={`${row.name} ${label}`}
            value={cells[name]}
            changed={cells[name] !== saved[name]}
            problem={problem}
            numeric={options.numeric ?? true}
            readOnly={!canChange}
            maxLength={name === 'choke' ? 16 : name === 'comments' ? 2000 : undefined}
            onChange={(value) => onChange(setTestCell(edits, row, name, value))}
          />
          {problem ? <Hint bad>{problem}</Hint> : options.under && <Hint>{options.under}</Hint>}
        </div>
      </td>
    )
  }

  /** Under a figure: its unit, and with hours the daily rate it works out to. */
  function under(name: 'oil' | 'water' | 'gas'): string | undefined {
    if (cells[name].trim() === '') {
      return undefined
    }

    const unit = name === 'gas' ? 'MCF' : 'bbl'
    if (!byVolume) {
      return `${unit}/d`
    }

    const net = name === 'gas' && cells.gasInjected.trim() !== '' ? ' net' : ''
    return rates ? `${unit} · ${barrels(rates[name])} ${unit}/d${net}` : unit
  }

  return (
    <tr className={rowClass}>
      <th scope="row" className="px-2 py-2 text-left align-top font-medium whitespace-nowrap max-md:block max-md:px-0">
        {canOpenWells && row.wellId ? (
          <Link to="/wells/$wellId/tests" params={{ wellId: row.wellId }} className="text-brand-700 underline-offset-2 hover:underline">
            {row.name}
          </Link>
        ) : (
          row.name
        )}
        {row.liftTypeName && <span className="block text-xs font-normal text-slate-500">{row.liftTypeName}</span>}
      </th>
      <td className={`${tdClass} whitespace-nowrap text-slate-600`} data-label="Last test">
        {row.lastDate === null ? (
          <span className="text-slate-400">never tested</span>
        ) : (
          <span>
            {dayText(row.lastDate)}
            <span className="block text-xs tabular-nums">
              {barrels(row.lastOilRate ?? 0)} / {barrels(row.lastWaterRate ?? 0)} / {plain(row.lastGasRate ?? 0)}
            </span>
          </span>
        )}
      </td>
      {cell('hours', 'hours', 'Hours', { width: 'w-20' })}
      {cell('oil', 'oil', 'Oil', { under: under('oil'), width: 'w-24' })}
      {cell('water', 'water', 'Water', { under: under('water'), width: 'w-24' })}
      {cell('gas', 'gas', 'Gas', { under: under('gas'), width: 'w-28' })}
      {cell('gasInjected', 'gas injected', 'Gas injected', { under: cells.gasInjected.trim() !== '' ? 'MCF' : undefined, width: 'w-20' })}
      {cell('tubing', 'tubing psi', 'Tbg psi')}
      {cell('casing', 'casing psi', 'Csg psi')}
      {cell('line', 'line psi', 'Line psi')}
      {cell('choke', 'choke', 'Choke', { numeric: false, width: 'w-20' })}
      {cell('strokes', 'strokes per minute', 'SPM', { width: 'w-14' })}
      {cell('strokeLength', 'stroke length', 'Stroke', { width: 'w-14' })}
      <td className={tdClass} data-label="Alloc.">
        <input
          type="checkbox"
          aria-label={`${row.name} use for allocation`}
          className="mt-2.5 size-4"
          checked={cells.useForAllocation === '1'}
          disabled={!canChange}
          onChange={(e) => onChange(setTestCell(edits, row, 'useForAllocation', e.target.checked ? '1' : ''))}
        />
      </td>
      {cell('comments', 'comment', 'Comment', { numeric: false, width: 'w-40', under: removing ? 'This test will be removed.' : undefined })}
      <td className={`${tdClass} whitespace-nowrap`}>
        {canChange && anything && (
          <Button variant="outline" size="sm" aria-label={`Clear ${row.name}`} onClick={() => onChange(clearTestRow(edits, row))}>
            Clear
          </Button>
        )}
      </td>
    </tr>
  )
}
