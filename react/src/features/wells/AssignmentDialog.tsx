import { useState, type FormEvent } from 'react'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { FormError } from '@/components/ui/field-error'
import { useCorrectAssignment, useRecordChange, type Assignment, type Completion } from './api'
import { AssignmentFields, assignmentToForm, formToAssignment } from './AssignmentFields'
import { todayIso } from './format'
import { LeaveAccessDialog } from './LeaveAccessDialog'

interface Props {
  wellId: string
  completion: Completion
  /** The well's name, for the question asked when a change would take it out of the user's access. */
  wellName?: string
  /**
   * "record" adds an entry to the history with a new effective date.
   * "correct" changes an entry that was recorded wrongly.
   */
  mode: 'record' | 'correct'
  /** The entry to correct. Required in correct mode. */
  entry?: Assignment
  onClose: () => void
}

export function AssignmentDialog({ wellId, completion, wellName, mode, entry, onClose }: Props) {
  const correcting = mode === 'correct' && entry !== undefined
  const original = assignmentToForm(correcting ? entry : completion.current)
  const [form, setForm] = useState(correcting ? original : { ...original, effectiveDate: todayIso(), comments: '' })

  const record = useRecordChange(wellId, completion.id)
  const correct = useCorrectAssignment(wellId, completion.id)
  const mutation = correcting ? correct : record

  function submit(event: FormEvent) {
    event.preventDefault()
    const input = formToAssignment(form)
    if (correcting) {
      correct.mutate({ ...input, assignmentId: entry.id }, { onSuccess: onClose })
    } else {
      record.mutate(input, { onSuccess: onClose })
    }
  }

  return (
    <Dialog open onOpenChange={(open) => !open && onClose()}>
      <DialogContent className="max-w-2xl">
        <DialogHeader>
          <DialogTitle>{correcting ? 'Correct this entry' : 'Record a change'}</DialogTitle>
          <DialogDescription>
            {correcting
              ? 'Use this when the entry was recorded wrongly. The history keeps one entry for this date.'
              : 'Use this when something changed in the field. The history gains a new entry from the effective date.'}
          </DialogDescription>
        </DialogHeader>
        <form onSubmit={submit} className="space-y-4">
          <AssignmentFields
            idPrefix="assignment"
            value={form}
            onChange={setForm}
            // A change keeps what the well has now; a correction keeps what the entry had.
            keep={original}
            error={mutation.error}
          />
          <FormError error={mutation.error} fields={['effectiveDate']} />
          <DialogFooter>
            <Button variant="outline" onClick={onClose}>
              Cancel
            </Button>
            <Button type="submit" disabled={mutation.isPending}>
              {correcting ? 'Save correction' : 'Record change'}
            </Button>
          </DialogFooter>
        </form>
        <LeaveAccessDialog mutation={mutation} wellName={wellName ?? 'the well'} />
      </DialogContent>
    </Dialog>
  )
}
