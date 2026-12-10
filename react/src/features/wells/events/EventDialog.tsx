import { useState } from 'react'
import { SelectField, TextField } from '@/components/ui/form-fields'
import { listKinds, useListItems } from '@/features/setup/api'
import { numeric, RecordDialog } from '../detail/RecordDialog'
import { numberOrNull, textOrNull } from '../format'
import { categoryLabels, eventCategories, useSaveEvent, useSaveFieldEvent, type EventCategory, type WellEventDetail } from './api'
import { expenseClassLabels } from './costs/api'
import { joinTime, splitTime } from './format'
import { TimeFields, useReasonOptions } from './MarkDialogs'

interface Props {
  wellId: string
  /** The event being changed; left out to add one. */
  event?: WellEventDetail
  /** Only what is entered from the field: the two times, the reason and the comments. */
  fieldOnly?: boolean
  onClose: () => void
}

/**
 * The whole of an event, for someone who may edit wells; or, for someone with field entry only, the
 * four things that are entered from the field, sent to their own address so nothing else can change.
 */
export function EventDialog({ wellId, event, fieldOnly = false, onClose }: Props) {
  const down = splitTime(event?.downFrom)
  const back = splitTime(event?.backOn)
  const [summary, setSummary] = useState(event?.summary ?? '')
  const [category, setCategory] = useState(String(event?.category ?? eventCategories.subsurface))
  const [reasonId, setReasonId] = useState(event?.reasonId ?? '')
  const [statusId, setStatusId] = useState(event?.statusId ?? '')
  const [downDate, setDownDate] = useState(down.date)
  const [downTime, setDownTime] = useState(down.time)
  const [backDate, setBackDate] = useState(back.date)
  const [backTime, setBackTime] = useState(back.time)
  const [workStarted, setWorkStarted] = useState(event?.workStarted ?? '')
  const [workEnded, setWorkEnded] = useState(event?.workEnded ?? '')
  const [contractor, setContractor] = useState(event?.contractor ?? '')
  const [whatFailed, setWhatFailed] = useState(event?.whatFailed ?? '')
  const [failureCause, setFailureCause] = useState(event?.failureCause ?? '')
  const [failureDepth, setFailureDepth] = useState(event?.failureDepth == null ? '' : String(event.failureDepth))
  const [comments, setComments] = useState(event?.comments ?? '')
  const [expenseClass, setExpenseClass] = useState(event?.expenseClass == null ? '' : String(event.expenseClass))
  const statuses = useListItems(listKinds.eventStatus, !fieldOnly).data ?? []
  const reasons = useReasonOptions(event?.reasonId)
  const save = useSaveEvent(wellId)
  const saveField = useSaveFieldEvent(event?.id ?? '')
  const used = fieldOnly ? saveField : save

  const field = { downFrom: joinTime(downDate, downTime), backOn: joinTime(backDate, backTime), reasonId: textOrNull(reasonId), comments: textOrNull(comments) }

  function submit() {
    if (fieldOnly) {
      saveField.mutate(field, { onSuccess: onClose })
      return
    }

    save.mutate(
      {
        id: event?.id,
        category: Number(category) as EventCategory,
        summary: summary.trim(),
        reasonId: field.reasonId,
        statusId: textOrNull(statusId),
        downFrom: field.downFrom,
        backOn: field.backOn,
        workStarted: textOrNull(workStarted),
        workEnded: textOrNull(workEnded),
        contractor: textOrNull(contractor),
        whatFailed: textOrNull(whatFailed),
        failureCause: textOrNull(failureCause),
        failureDepth: numberOrNull(failureDepth),
        comments: field.comments,
        expenseClass: expenseClass === '' ? null : (Number(expenseClass) as 1 | 2 | 3),
      },
      { onSuccess: onClose },
    )
  }

  const times = (
    <>
      <TimeFields id="event-down" label="Down from" date={downDate} time={downTime} onDate={setDownDate} onTime={setDownTime} />
      <TimeFields id="event-back" label="Back on" date={backDate} time={backTime} onDate={setBackDate} onTime={setBackTime} />
    </>
  )
  const reason = (
    <SelectField id="event-reason" label="Reason" value={reasonId} onChange={setReasonId} empty="">
      {reasons}
    </SelectField>
  )
  const notes = <TextField id="event-comments" label="Comments" maxLength={2000} value={comments} onChange={setComments} />

  return (
    <RecordDialog
      title={event ? (fieldOnly ? 'Edit times and reason' : 'Edit event') : 'Add an event'}
      description={fieldOnly ? 'When the well went down and came back on, and why. The rest of the event is kept by someone who may edit wells.' : 'What happened to the well. Leave the down time empty if it kept producing.'}
      error={used.error}
      fields={[]}
      busy={used.isPending}
      wide={!fieldOnly}
      onClose={onClose}
      onSubmit={submit}
    >
      {fieldOnly ? (
        <>
          {times}
          {reason}
          {notes}
        </>
      ) : (
        <>
          <TextField id="event-summary" label="Summary" required maxLength={120} value={summary} onChange={setSummary} />
          <div className="grid grid-cols-3 gap-4">
            <SelectField id="event-category" label="Category" value={category} onChange={setCategory}>
              {Object.entries(categoryLabels).map(([value, label]) => (
                <option key={value} value={value}>
                  {label}
                </option>
              ))}
            </SelectField>
            {reason}
            <SelectField id="event-status" label="Status" value={statusId} onChange={setStatusId} empty="">
              {statuses
                .filter((x) => x.isActive || x.id === event?.statusId)
                .map((x) => (
                  <option key={x.id} value={x.id}>
                    {x.name}
                  </option>
                ))}
            </SelectField>
          </div>
          <div className="grid grid-cols-2 gap-4">{times}</div>
          <div className="grid grid-cols-3 gap-4">
            <TextField id="event-work-started" label="Work started" type="date" value={workStarted} onChange={setWorkStarted} />
            <TextField id="event-work-ended" label="Work ended" type="date" value={workEnded} onChange={setWorkEnded} />
            <TextField id="event-contractor" label="Rig or contractor" maxLength={80} value={contractor} onChange={setContractor} />
          </div>
          <div className="grid grid-cols-3 gap-4">
            <TextField id="event-failed" label="What failed" maxLength={120} value={whatFailed} onChange={setWhatFailed} />
            <TextField id="event-cause" label="Cause" maxLength={120} value={failureCause} onChange={setFailureCause} />
            <TextField id="event-depth" label="Depth (ft)" {...numeric} value={failureDepth} onChange={setFailureDepth} />
          </div>
          <SelectField id="event-class" label="Expense class" value={expenseClass} onChange={setExpenseClass} empty="Not set" help="How the job's cost is budgeted.">
            {Object.entries(expenseClassLabels).map(([value, label]) => (
              <option key={value} value={value}>
                {label}
              </option>
            ))}
          </SelectField>
          {notes}
        </>
      )}
    </RecordDialog>
  )
}
