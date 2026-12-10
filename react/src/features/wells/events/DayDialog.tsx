import { useState } from 'react'
import { TextField } from '@/components/ui/form-fields'
import { RecordDialog } from '../detail/RecordDialog'
import { numberOrNull, textOrNull, todayIso } from '../format'
import { useSaveDay, type EventDay } from './api'

/** One line of an event's daily log: the date, the hours, and what was done. */
export function DayDialog({
  eventId,
  summary,
  day,
  hoursFromLog = false,
  onClose,
}: {
  eventId: string
  summary: string
  day?: EventDay
  /** A drilling job's day: its hours follow its time log once it has one. */
  hoursFromLog?: boolean
  onClose: () => void
}) {
  const [workDate, setWorkDate] = useState(day?.workDate ?? todayIso())
  const [hours, setHours] = useState(day?.hours == null ? '' : String(day.hours))
  const [narrative, setNarrative] = useState(day?.narrative ?? '')
  const save = useSaveDay(eventId)

  return (
    <RecordDialog
      title={day ? 'Edit day' : 'Add a day'}
      description={summary}
      error={save.error}
      fields={[]}
      busy={save.isPending}
      onClose={onClose}
      onSubmit={() => save.mutate({ id: day?.id, workDate, hours: numberOrNull(hours), narrative: textOrNull(narrative) }, { onSuccess: onClose })}
    >
      <div className="grid grid-cols-2 gap-4">
        <TextField id="day-date" label="Date" type="date" required value={workDate} onChange={setWorkDate} />
        <TextField
          id="day-hours"
          label="Hours"
          type="number"
          step="any"
          min={0}
          max={24}
          value={hours}
          onChange={setHours}
          help={hoursFromLog ? 'Once the day has a time log, its hours are where the log ends.' : undefined}
        />
      </div>
      <div>
        <label htmlFor="day-narrative" className="mb-1 block text-sm font-medium text-slate-700">
          What was done
        </label>
        <textarea
          id="day-narrative"
          rows={4}
          maxLength={2000}
          value={narrative}
          onChange={(e) => setNarrative(e.target.value)}
          className="w-full rounded-md border border-slate-300 px-3 py-2 text-sm shadow-sm focus:outline-2 focus:outline-offset-1 focus:outline-brand-600"
        />
      </div>
    </RecordDialog>
  )
}
