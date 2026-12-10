import type { FormEvent, ReactNode } from 'react'
import { Button } from '@/components/ui/button'
import { ConfirmDialog } from '@/components/ui/confirm-dialog'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { FormError } from '@/components/ui/field-error'
import { useDeleteRecord, type RecordName } from './api'

interface Props {
  title: string
  /** Where the record belongs: the wellbore or completion. */
  description: string
  /** The save's refusal, if any. Shown at the foot unless it is about one of `fields`. */
  error: unknown
  /** The fields that show their own refusals. */
  fields: string[]
  busy: boolean
  wide?: boolean
  /** What the button that saves says. "Save" unless the form is one action, like marking a well down. */
  submitLabel?: string
  onSubmit: () => void
  onClose: () => void
  children: ReactNode
}

/** The frame every downhole record's form sits in. */
export function RecordDialog({ title, description, error, fields, busy, wide, submitLabel = 'Save', onSubmit, onClose, children }: Props) {
  function submit(event: FormEvent) {
    event.preventDefault()
    onSubmit()
  }

  return (
    <Dialog open onOpenChange={(open) => !open && onClose()}>
      <DialogContent className={wide ? 'max-w-2xl' : undefined}>
        <DialogHeader>
          <DialogTitle>{title}</DialogTitle>
          <DialogDescription>{description}</DialogDescription>
        </DialogHeader>
        <form onSubmit={submit} className="space-y-4">
          {children}
          <FormError error={error} fields={fields} />
          <DialogFooter>
            <Button variant="outline" onClick={onClose}>
              Cancel
            </Button>
            <Button type="submit" disabled={busy}>
              {submitLabel}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}

interface DeleteProps {
  wellId: string
  record: RecordName
  id: string
  /** What is being deleted, as the question names it: "the hole section from 0 to 500 ft". */
  what: string
  onClose: () => void
}

/** Asks before deleting one downhole record. */
export function DeleteRecordDialog({ wellId, record, id, what, onClose }: DeleteProps) {
  const remove = useDeleteRecord(wellId, record)
  return (
    <ConfirmDialog
      title={`Delete ${what}?`}
      description="It is removed from the well's record. This cannot be undone from the screen."
      confirmLabel="Delete"
      error={remove.error}
      busy={remove.isPending}
      onConfirm={() => remove.mutate(id, { onSuccess: onClose })}
      onClose={onClose}
    />
  )
}

/** The Edit and Delete buttons at the end of a record's row. Renders nothing without either permission. */
export function RowActions({
  what,
  canEdit,
  canDelete,
  onEdit,
  onDelete,
}: {
  /** The record as a button names it: "hole section 0 to 500 ft". */
  what: string
  canEdit: boolean
  canDelete: boolean
  onEdit: () => void
  onDelete: () => void
}) {
  return (
    <span className="space-x-2 whitespace-nowrap">
      {canEdit && (
        <Button variant="outline" size="sm" aria-label={`Edit ${what}`} onClick={onEdit}>
          Edit
        </Button>
      )}
      {canDelete && (
        <Button variant="outline" size="sm" aria-label={`Delete ${what}`} onClick={onDelete}>
          Delete
        </Button>
      )}
    </span>
  )
}

/** Props for a depth, diameter or count field: a number that cannot be negative. */
export const numeric = { type: 'number', step: 'any', min: 0 } as const
