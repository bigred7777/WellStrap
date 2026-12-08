import { useState, type FormEvent } from 'react'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { FormError } from '@/components/ui/field-error'
import { useSaveWellbore, type Wellbore } from './api'
import { formToWellbore, WellboreFormFields, wellboreToForm } from './WellFormFields'

interface Props {
  wellId: string
  /** The wellbore to edit. Leave out to add one (a sidetrack). */
  wellbore?: Wellbore
  onClose: () => void
}

export function WellboreDialog({ wellId, wellbore, onClose }: Props) {
  const [form, setForm] = useState(wellboreToForm(wellbore))
  const save = useSaveWellbore(wellId)

  function submit(event: FormEvent) {
    event.preventDefault()
    save.mutate({ ...formToWellbore(form), wellboreId: wellbore?.id }, { onSuccess: onClose })
  }

  return (
    <Dialog open onOpenChange={(open) => !open && onClose()}>
      <DialogContent className="max-w-2xl">
        <DialogHeader>
          <DialogTitle>{wellbore ? `Edit wellbore ${wellbore.number}` : 'Add a wellbore'}</DialogTitle>
          {!wellbore && (
            <DialogDescription>Add a wellbore for a sidetrack or a re-drill. The original hole keeps its own record.</DialogDescription>
          )}
        </DialogHeader>
        <form onSubmit={submit} className="space-y-4">
          <WellboreFormFields idPrefix="wellbore" value={form} onChange={setForm} error={save.error} />
          <FormError error={save.error} fields={['latitude', 'plugBackDepth']} />
          <DialogFooter>
            <Button variant="outline" onClick={onClose}>
              Cancel
            </Button>
            <Button type="submit" disabled={save.isPending}>
              Save
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
