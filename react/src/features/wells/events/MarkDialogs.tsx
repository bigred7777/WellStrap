import { useState } from 'react'
import { SelectField, TextField } from '@/components/ui/form-fields'
import { listKinds, useListItems } from '@/features/setup/api'
import { RecordDialog } from '../detail/RecordDialog'
import { textOrNull } from '../format'
import { useMarkBackOn, useMarkDown, type WellEvent } from './api'
import { tenantZone, zoneLabel } from '@/lib/tenantTime'
import { formatTime, joinTime, nowLocal } from './format'

/**
 * The reasons still in use, and the one already chosen even if it no longer is, as options. A hook and
 * not a component: the options must be rendered by the component that renders the select, or the select
 * does not show a value whose option arrived after it did.
 */
export function useReasonOptions(current?: string | null) {
  const reasons = useListItems(listKinds.eventReason).data ?? []
  return reasons
    .filter((x) => x.isActive || x.id === current)
    .map((x) => (
      <option key={x.id} value={x.id}>
        {x.name}
      </option>
    ))
}

/** A date and a time side by side: one moment by the organization's clock, whose zone is named under the time. */
export function TimeFields({
  id, label, date, time, onDate, onTime, required,
}: {
  id: string
  label: string
  date: string
  time: string
  onDate: (value: string) => void
  onTime: (value: string) => void
  required?: boolean
}) {
  return (
    <div className="grid grid-cols-2 gap-4">
      <TextField id={`${id}-date`} label={label} type="date" required={required} max={nowLocal().date} value={date} onChange={onDate} />
      <TextField
        id={`${id}-time`} label="Time" type="time" required={required} value={time} onChange={onTime} aria-label={`${label}, time`}
        help={zoneLabel(tenantZone()) || undefined}
      />
    </div>
  )
}

/** The pumper's quick mark: the well stopped producing, when, and why. */
export function MarkDownDialog({ wellId, wellName, onClose }: { wellId: string; wellName: string; onClose: () => void }) {
  const [now] = useState(nowLocal)
  const [date, setDate] = useState(now.date)
  const [time, setTime] = useState(now.time)
  const [reasonId, setReasonId] = useState('')
  const [comments, setComments] = useState('')
  const mark = useMarkDown(wellId)
  const reasons = useReasonOptions()

  return (
    <RecordDialog
      title={`Mark down · ${wellName}`}
      description="The well stops taking a share of its battery's production from this time."
      error={mark.error}
      fields={[]}
      busy={mark.isPending}
      submitLabel="Mark down"
      onClose={onClose}
      onSubmit={() => mark.mutate({ downFrom: joinTime(date, time)!, reasonId: textOrNull(reasonId), comments: textOrNull(comments) }, { onSuccess: onClose })}
    >
      <TimeFields id="down" label="Down from" date={date} time={time} onDate={setDate} onTime={setTime} required />
      <SelectField id="down-reason" label="Reason" value={reasonId} onChange={setReasonId} empty="">
        {reasons}
      </SelectField>
      <TextField id="down-comments" label="Comments" maxLength={2000} value={comments} onChange={setComments} />
    </RecordDialog>
  )
}

/** Marks back on the event that has the well down. */
export function BackOnDialog({ event, onClose }: { event: WellEvent; onClose: () => void }) {
  const [now] = useState(nowLocal)
  const [date, setDate] = useState(now.date)
  const [time, setTime] = useState(now.time)
  const [comments, setComments] = useState('')
  const mark = useMarkBackOn(event.id)

  return (
    <RecordDialog
      title={`Back on · ${event.wellName}`}
      description={`Down since ${formatTime(event.downFrom)}. The well takes its share again from this time.`}
      error={mark.error}
      fields={[]}
      busy={mark.isPending}
      submitLabel="Back on"
      onClose={onClose}
      onSubmit={() => mark.mutate({ backOn: joinTime(date, time)!, comments: textOrNull(comments) }, { onSuccess: onClose })}
    >
      <TimeFields id="back" label="Back on" date={date} time={time} onDate={setDate} onTime={setTime} required />
      <TextField id="back-comments" label="Comments" maxLength={2000} value={comments} onChange={setComments} />
    </RecordDialog>
  )
}
