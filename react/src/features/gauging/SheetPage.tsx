import { Link, useBlocker, useNavigate, useParams } from '@tanstack/react-router'
import { useEffect, useMemo, useState, type KeyboardEvent, type ReactNode } from 'react'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { ErrorMessage } from '@/components/ui/error-message'
import { Input } from '@/components/ui/input'
import { formatDate, todayIso } from '@/features/wells/format'
import { ApiError } from '@/lib/api/client'
import { useSaveSheet, useSheet, type Sheet } from './api'
import { DaySummary } from './DaySummary'
import { dayText, longDayText } from './format'
import { addDays } from './math'
import { isIsoDate } from './search'
import { DirectRow, MeterRows, TankRows, TicketRows } from './SheetRows'
import { changeCount, liveProduction, noEdits, readSheet, type SheetEdits } from './sheetState'

/** The entry sheet of one battery and day, from the address. */
export function SheetPage() {
  const params = useParams({ strict: false }) as { batteryId: string; date: string }
  const today = todayIso()
  if (!isIsoDate(params.date) || params.date > today) {
    return (
      <div>
        <BackLink date={today} />
        <p className="mt-4 text-sm text-slate-700">
          {isIsoDate(params.date) ? 'A day after today cannot be gauged yet.' : 'That is not a date.'}{' '}
          <Link to="/gauging/$batteryId/$date" params={{ batteryId: params.batteryId, date: today }} className="text-brand-700 underline">
            Open today&apos;s sheet
          </Link>
        </p>
      </div>
    )
  }

  // A different battery or day is a different sheet: nothing typed carries over.
  return <SheetFor key={`${params.batteryId}/${params.date}`} batteryId={params.batteryId} date={params.date} />
}

function BackLink({ date }: { date: string }) {
  return (
    <Link to="/gauging" search={(date < todayIso() ? { date } : {}) as never} className="text-sm text-brand-700 underline-offset-2 hover:underline">
      ← Gauging
    </Link>
  )
}

function SheetFor({ batteryId, date }: { batteryId: string; date: string }) {
  const sheet = useSheet(batteryId, date)
  if (!sheet.data) {
    return (
      <div>
        <BackLink date={date} />
        <div className="mt-4">
          <ErrorMessage error={sheet.error} />
          {sheet.isPending && <p role="status" className="text-sm text-slate-500">Loading the sheet…</p>}
        </div>
      </div>
    )
  }

  return <SheetForm sheet={sheet.data} reload={() => sheet.refetch()} isReloading={sheet.isFetching} />
}

function Card({ title, children }: { title: string; children: ReactNode }) {
  return (
    <section aria-label={title} className="rounded-xl border border-slate-200 bg-white p-6">
      <h2 className="mb-3 text-base font-semibold text-slate-900">{title}</h2>
      {children}
    </section>
  )
}

function SheetForm({ sheet, reload, isReloading }: { sheet: Sheet; reload: () => Promise<unknown>; isReloading: boolean }) {
  const navigate = useNavigate()
  const today = todayIso()
  const { batteryId, date } = { batteryId: sheet.batteryId, date: sheet.date }
  const [edits, setEdits] = useState<SheetEdits>(noEdits)
  const [savedAt, setSavedAt] = useState<string | null>(null)
  const save = useSaveSheet(batteryId, date)

  const { input, problems } = useMemo(() => readSheet(sheet, edits), [sheet, edits])
  const changed = changeCount(sheet, edits)
  const dirty = changed > 0
  const live = useMemo(() => (dirty ? liveProduction(sheet, edits) : null), [sheet, edits, dirty])
  const canChange = sheet.canChange
  const canSave = canChange && dirty && problems.length === 0 && !save.isPending
  const sheetChanged = save.error instanceof ApiError && save.error.code === 'WellStrap:Gauging:SheetChanged'

  // Leaving with something typed asks first, whether by a link, the day buttons, Back or closing the tab.
  const blocker = useBlocker({ shouldBlockFn: () => dirty, enableBeforeUnload: () => dirty, withResolver: true })

  function change(next: SheetEdits) {
    setEdits(next)
    setSavedAt(null)
    if (save.error && !sheetChanged) {
      save.reset()
    }
  }

  function runSave(then?: () => void) {
    save.mutate(input, {
      onSuccess: () => {
        setEdits(noEdits)
        setSavedAt(sheet.date)
        then?.()
      },
    })
  }

  // Ctrl+S saves, as people expect of a sheet.
  useEffect(() => {
    function onKey(event: globalThis.KeyboardEvent) {
      if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 's') {
        event.preventDefault()
        if (canSave) {
          runSave()
        }
      }
    }

    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  })

  /** Enter moves to the next cell, as on a ten-key, instead of doing nothing. */
  function onEnter(event: KeyboardEvent<HTMLDivElement>) {
    const target = event.target as HTMLElement
    if (event.key !== 'Enter' || target.tagName !== 'INPUT') {
      return
    }

    event.preventDefault()
    const cells = Array.from(event.currentTarget.querySelectorAll<HTMLElement>('input:not([disabled]):not([readonly]), select:not([disabled])'))
    cells[cells.indexOf(target) + 1]?.focus()
  }

  const go = (to: string) => void navigate({ to: '/gauging/$batteryId/$date', params: { batteryId, date: to } })
  const rows = { sheet, edits, problems, canChange, onChange: change }
  const counts = [
    sheet.tanks.length === 1 ? '1 tank' : `${sheet.tanks.length} tanks`,
    sheet.meters.length === 1 ? '1 meter' : `${sheet.meters.length} meters`,
  ]

  return (
    <div className="space-y-4">
      <div>
        <BackLink date={date} />
        <div className="mt-2 flex flex-wrap items-end justify-between gap-3">
          <div>
            <h1 className="text-2xl font-semibold">{sheet.batteryName}</h1>
            <p className="text-sm text-slate-600">{[longDayText(date), sheet.routeName, ...counts].filter(Boolean).join(' · ')}</p>
          </div>
          <div className="flex flex-wrap items-end gap-2">
            <Button variant="outline" aria-label={`Previous day, ${dayText(addDays(date, -1))}`} onClick={() => go(addDays(date, -1))}>
              ← {dayText(addDays(date, -1))}
            </Button>
            <Input
              aria-label="Day"
              type="date"
              max={today}
              value={date}
              onChange={(e) => isIsoDate(e.target.value) && e.target.value <= today && go(e.target.value)}
              className="w-44"
            />
            <Button variant="outline" aria-label="Next day" disabled={date >= today} onClick={() => go(addDays(date, 1))}>
              Next day →
            </Button>
            <Button asChild variant="outline">
              <Link to="/gauging/tests/$batteryId/$date" params={{ batteryId, date }}>
                Well tests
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

      <div className="space-y-4" onKeyDown={onEnter}>
        <Card title="Tanks">
          <TankRows {...rows} />
          {sheet.tanks.length > 0 && canChange && (
            <p className="mt-2 text-xs text-slate-500">
              Type a height as feet and inches (<strong>14 3</strong>, <strong>14-3.5</strong>, <strong>14&apos;3 1/2&quot;</strong>) or as
              inches (<strong>84.5</strong>). What was understood shows under the cell. Empty a cell to remove its entry.
            </p>
          )}
        </Card>
        {sheet.meters.length > 0 && (
          <Card title="Meters">
            <MeterRows {...rows} />
          </Card>
        )}
        {sheet.tanks.length > 0 && (
          <Card title="Run tickets">
            <TicketRows {...rows} />
          </Card>
        )}
        <Card title="Direct entry">
          <DirectRow {...rows} />
        </Card>
      </div>

      <DaySummary day={dirty ? live : sheet.production} isLive={dirty} previous={sheet.previousProduction} />

      {canChange && (
        <div className="sticky bottom-0 -mx-4 flex flex-wrap items-center gap-3 border-t border-slate-200 bg-white/95 px-4 py-3 backdrop-blur">
          <p role="status" className="text-sm text-slate-600">
            {dirty
              ? `${changed} ${changed === 1 ? 'change' : 'changes'} not saved${problems.length > 0 ? ` · ${problems.length} ${problems.length === 1 ? 'cell' : 'cells'} to fix` : ''}`
              : savedAt
                ? date < today
                  ? 'Saved. Later days that start from this one were worked out again.'
                  : 'Saved.'
                : 'Nothing to save.'}
          </p>
          <div className="ml-auto flex items-center gap-2">
            {dirty && (
              <Button variant="outline" onClick={() => change(noEdits)}>
                Discard changes
              </Button>
            )}
            <Button disabled={!canSave} onClick={() => runSave()}>
              Save
            </Button>
          </div>
          {save.error && !sheetChanged && (
            <div className="w-full">
              <ErrorMessage error={save.error} />
            </div>
          )}
        </div>
      )}

      {sheetChanged && (
        <Dialog open onOpenChange={() => undefined}>
          <DialogContent>
            <DialogHeader>
              <DialogTitle>This sheet was changed by someone else</DialogTitle>
              <DialogDescription>
                Someone saved {sheet.batteryName} for {dayText(date)} while you were typing. Nothing of yours was saved. Reload to see
                their entries; what you typed is kept in the cells so you can check it against theirs.
              </DialogDescription>
            </DialogHeader>
            <DialogFooter>
              <Button
                disabled={isReloading}
                onClick={() => {
                  void reload().then(() => save.reset())
                }}
              >
                Reload the sheet
              </Button>
            </DialogFooter>
          </DialogContent>
        </Dialog>
      )}

      {blocker.status === 'blocked' && !sheetChanged && (
        <Dialog open onOpenChange={(open) => !open && blocker.reset()}>
          <DialogContent>
            <DialogHeader>
              <DialogTitle>Leave without saving?</DialogTitle>
              <DialogDescription>
                {sheet.batteryName} for {dayText(date)} has {changed} {changed === 1 ? 'change that is' : 'changes that are'} not saved.
              </DialogDescription>
            </DialogHeader>
            <ErrorMessage error={save.error} />
            <DialogFooter>
              <Button variant="outline" className="mr-auto" onClick={() => blocker.proceed()}>
                Leave and discard
              </Button>
              <Button variant="outline" onClick={() => blocker.reset()}>
                Stay
              </Button>
              <Button disabled={!canSave} onClick={() => runSave(() => blocker.proceed())}>
                Save and go
              </Button>
            </DialogFooter>
          </DialogContent>
        </Dialog>
      )}
    </div>
  )
}
