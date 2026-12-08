import { useState, type FormEvent, type ReactNode } from 'react'
import { Button } from '@/components/ui/button'
import { ConfirmDialog } from '@/components/ui/confirm-dialog'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { ErrorMessage } from '@/components/ui/error-message'
import { FormError } from '@/components/ui/field-error'

interface Props {
  title: string
  /** The battery the tank or meter belongs to. */
  description: string
  error: unknown
  /** The fields that show their own refusals. */
  fields: string[]
  busy: boolean
  onSubmit: () => void
  onClose: () => void
  /** Present when editing: what Delete does, what it is called, and how it went. */
  remove?: { what: string; run: () => void; error: unknown; busy: boolean }
  children: ReactNode
}

/** The frame a tank's or a meter's form sits in: the fields, Save, and Delete when there is something to delete. */
export function EquipmentDialog({ title, description, error, fields, busy, onSubmit, onClose, remove, children }: Props) {
  const [confirming, setConfirming] = useState(false)

  function submit(event: FormEvent) {
    event.preventDefault()
    onSubmit()
  }

  return (
    <Dialog open onOpenChange={(open) => !open && onClose()}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{title}</DialogTitle>
          <DialogDescription>{description}</DialogDescription>
        </DialogHeader>
        <form onSubmit={submit} className="space-y-4">
          {/* A refused delete is about the whole record, so it sits above the fields. */}
          {!confirming && <ErrorMessage error={remove?.error} />}
          {children}
          <FormError error={error} fields={fields} />
          <DialogFooter>
            {remove && (
              <Button variant="outline" className="mr-auto text-red-700" onClick={() => setConfirming(true)}>
                Delete
              </Button>
            )}
            <Button variant="outline" onClick={onClose}>
              Cancel
            </Button>
            <Button type="submit" disabled={busy}>
              Save
            </Button>
          </DialogFooter>
        </form>
        {confirming && remove && (
          <ConfirmDialog
            title={`Delete ${remove.what}?`}
            description="One that has entries cannot be deleted; make it inactive instead."
            confirmLabel="Delete"
            busy={remove.busy}
            onConfirm={() => {
              setConfirming(false)
              remove.run()
            }}
            onClose={() => setConfirming(false)}
          />
        )}
      </DialogContent>
    </Dialog>
  )
}

export const textAreaClass =
  'w-full rounded-md border border-slate-300 px-3 py-2 text-sm shadow-sm focus:border-brand-600 focus:outline-none'
