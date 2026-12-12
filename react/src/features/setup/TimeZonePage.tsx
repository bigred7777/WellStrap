import { useState, type FormEvent } from 'react'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { ErrorMessage } from '@/components/ui/error-message'
import { longDay, useSetTimeZone, useTimeZone, useTimeZoneChoices, wallClockText } from './timeZone'
import { ZoneField } from './ZoneField'

/**
 * The organization's time zone. Its clock decides what counts as today and now for everyone in the
 * organization, whatever their own device says.
 */
export function TimeZonePage() {
  const zone = useTimeZone()
  const [changing, setChanging] = useState(false)

  return (
    <div>
      <h1 className="text-2xl font-semibold">Time zone</h1>
      <p className="mt-1 max-w-2xl text-sm text-slate-600">
        This clock decides what counts as today and now for everyone in the organization, whatever their own device says.
      </p>
      <ErrorMessage error={zone.error} />
      {zone.data && (
        <div className="mt-6 max-w-xl rounded-xl border border-slate-200 bg-white p-5">
          <dl className="grid grid-cols-1 gap-y-1 text-sm sm:grid-cols-[11rem_1fr] sm:gap-y-2 [&>dd]:mb-2 sm:[&>dd]:mb-0">
            <dt className="font-medium text-slate-600">Time zone</dt>
            <dd>
              {zone.data.display}
              {!zone.data.isSet && (
                <Badge className="ml-2 bg-amber-100 whitespace-nowrap text-amber-900">
                  not set: using the server's
                </Badge>
              )}
            </dd>
            <dt className="font-medium text-slate-600">The time there now</dt>
            <dd>
              {wallClockText(zone.data.now)} {zone.data.shortName}
            </dd>
            <dt className="font-medium text-slate-600">Today</dt>
            <dd>{longDay(zone.data.today)}</dd>
          </dl>
          <div className="mt-4">
            <Button variant={zone.data.isSet ? 'outline' : 'default'} onClick={() => setChanging(true)}>
              {zone.data.isSet ? 'Change' : 'Set the time zone'}
            </Button>
          </div>
        </div>
      )}
      {changing && zone.data && <ChangeDialog current={zone.data.zone} onClose={() => setChanging(false)} />}
    </div>
  )
}

function ChangeDialog({ current, onClose }: { current: string; onClose(): void }) {
  const choices = useTimeZoneChoices()
  const save = useSetTimeZone()
  const [value, setValue] = useState(current)

  function submit(event: FormEvent) {
    event.preventDefault()
    save.mutate(value, { onSuccess: onClose })
  }

  return (
    <Dialog open onOpenChange={(open) => !open && onClose()}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Change the time zone</DialogTitle>
          <DialogDescription>The zone whose clock the organization works by.</DialogDescription>
        </DialogHeader>
        <form onSubmit={submit} className="space-y-4">
          <ErrorMessage error={choices.error} />
          <ZoneField id="time-zone" value={value} onChange={setValue} choices={choices.data} />
          <p role="note" className="rounded-lg border border-amber-200 bg-amber-50 px-3 py-2 text-sm text-amber-900">
            Dates and times already entered keep their values. A well marked down at 6:30 AM stays at 6:30 AM. What changes is which moment counts as
            "now" and which day counts as "today".
          </p>
          <ErrorMessage error={save.error} />
          <DialogFooter>
            <Button variant="outline" onClick={onClose}>
              Cancel
            </Button>
            <Button type="submit" disabled={save.isPending || !choices.data}>
              Save
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
