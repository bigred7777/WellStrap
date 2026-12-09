import { useEffect, type KeyboardEvent } from 'react'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { ErrorMessage } from '@/components/ui/error-message'
import { Input } from '@/components/ui/input'
import { todayIso } from '@/features/wells/format'
import { dayText } from './format'
import { addDays } from './math'
import { isIsoDate } from './search'

/* The parts every entry sheet shares: moving between days, the bar that saves, and the two questions a sheet asks. */

/** Previous day, a date to jump to, and next day, never past today. */
export function DayNav({ date, onGo }: { date: string; onGo: (date: string) => void }) {
  const today = todayIso()
  return (
    <div className="flex flex-wrap items-end gap-2">
      <Button variant="outline" aria-label={`Previous day, ${dayText(addDays(date, -1))}`} onClick={() => onGo(addDays(date, -1))}>
        ← {dayText(addDays(date, -1))}
      </Button>
      <Input
        aria-label="Day"
        type="date"
        max={today}
        value={date}
        onChange={(e) => isIsoDate(e.target.value) && e.target.value <= today && onGo(e.target.value)}
        className="w-44"
      />
      <Button variant="outline" aria-label="Next day" disabled={date >= today} onClick={() => onGo(addDays(date, 1))}>
        Next day →
      </Button>
    </div>
  )
}

/** Ctrl+S saves, as people expect of a sheet. */
export function useSaveKey(canSave: boolean, save: () => void) {
  useEffect(() => {
    function onKey(event: globalThis.KeyboardEvent) {
      if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 's') {
        event.preventDefault()
        if (canSave) {
          save()
        }
      }
    }

    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  })
}

/** Enter moves to the next cell, as on a ten-key, instead of doing nothing. */
export function enterMovesOn(event: KeyboardEvent<HTMLElement>) {
  const target = event.target as HTMLInputElement
  if (event.key !== 'Enter' || target.tagName !== 'INPUT' || target.type === 'checkbox') {
    return
  }

  event.preventDefault()
  const cells = Array.from(event.currentTarget.querySelectorAll<HTMLElement>('input:not([disabled]):not([readonly]), select:not([disabled])'))
  cells[cells.indexOf(target) + 1]?.focus()
}

interface SaveBarProps {
  /** How many rows differ from what is saved. */
  changed: number
  /** What a row is: "test", "reading". */
  noun: string
  problemCount: number
  /** Said once a save has gone through and nothing has been typed since. */
  savedText: string | null
  canSave: boolean
  error: unknown
  onDiscard: () => void
  onSave: () => void
}

/** The bar at the foot of a sheet: what is waiting, and the buttons that save or discard it. */
export function SaveBar({ changed, noun, problemCount, savedText, canSave, error, onDiscard, onSave }: SaveBarProps) {
  const waiting = `${changed} ${changed === 1 ? noun : `${noun}s`} not saved`
  const toFix = problemCount > 0 ? ` · ${problemCount} ${problemCount === 1 ? 'cell' : 'cells'} to fix` : ''
  return (
    <div className="sticky bottom-0 -mx-4 flex flex-wrap items-center gap-3 border-t border-slate-200 bg-white/95 px-4 py-3 backdrop-blur">
      <p role="status" className="text-sm text-slate-600">
        {changed > 0 ? waiting + toFix : (savedText ?? 'Nothing to save.')}
      </p>
      <div className="ml-auto flex items-center gap-2">
        {changed > 0 && (
          <Button variant="outline" onClick={onDiscard}>
            Discard changes
          </Button>
        )}
        <Button disabled={!canSave} onClick={onSave}>
          Save
        </Button>
      </div>
      {error != null && (
        <div className="w-full">
          <ErrorMessage error={error} />
        </div>
      )}
    </div>
  )
}

/** Shown when a save was refused because someone else saved the same sheet first. */
export function SheetChangedDialog({ what, isReloading, onReload }: { what: string; isReloading: boolean; onReload: () => void }) {
  return (
    <Dialog open onOpenChange={() => undefined}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>This sheet was changed by someone else</DialogTitle>
          <DialogDescription>
            Someone saved {what} while you were typing. Nothing of yours was saved. Reload to see their entries; what you typed is kept
            in the cells so you can check it against theirs.
          </DialogDescription>
        </DialogHeader>
        <DialogFooter>
          <Button disabled={isReloading} onClick={onReload}>
            Reload the sheet
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}

interface LeaveProps {
  what: string
  changed: number
  canSave: boolean
  error: unknown
  onLeave: () => void
  onStay: () => void
  onSaveAndGo: () => void
}

/** Asks before leaving a sheet with something typed. */
export function LeaveDialog({ what, changed, canSave, error, onLeave, onStay, onSaveAndGo }: LeaveProps) {
  return (
    <Dialog open onOpenChange={(open) => !open && onStay()}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Leave without saving?</DialogTitle>
          <DialogDescription>
            {what} has {changed} {changed === 1 ? 'change that is' : 'changes that are'} not saved.
          </DialogDescription>
        </DialogHeader>
        <ErrorMessage error={error} />
        <DialogFooter>
          <Button variant="outline" className="mr-auto" onClick={onLeave}>
            Leave and discard
          </Button>
          <Button variant="outline" onClick={onStay}>
            Stay
          </Button>
          <Button disabled={!canSave} onClick={onSaveAndGo}>
            Save and go
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
