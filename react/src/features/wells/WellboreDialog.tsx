import { useState, type FormEvent } from 'react'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { FormError } from '@/components/ui/field-error'
import { SelectField } from '@/components/ui/form-fields'
import { useSaveWellbore, type Wellbore } from './api'
import { ownerTitle } from './detail/format'
import { formToWellbore, WellboreFormFields, wellboreToForm } from './WellFormFields'

interface Props {
  wellId: string
  /** The wellbore to edit. Leave out to add one (a sidetrack). */
  wellbore?: Wellbore
  /** The well's other wellbores, any of which this one may have been sidetracked from. */
  others: Wellbore[]
  onClose: () => void
}

export function WellboreDialog({ wellId, wellbore, others, onClose }: Props) {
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
          {others.length > 0 && (
            <SelectField
              id="wellbore-parent"
              label="Sidetracked from"
              value={form.parentWellboreId}
              onChange={(parentWellboreId) => setForm({ ...form, parentWellboreId })}
              empty="Not a sidetrack"
              error={save.error}
              field="parentWellboreId"
              help="With the kick-off point, this lets the schematic show the parent's casing above the sidetrack."
            >
              {others.map((x) => (
                <option key={x.id} value={x.id}>
                  {ownerTitle('Wellbore', x.number, x.name)}
                </option>
              ))}
            </SelectField>
          )}
          <WellboreFormFields idPrefix="wellbore" value={form} onChange={setForm} error={save.error} />
          <FormError error={save.error} fields={['latitude', 'plugBackDepth', 'parentWellboreId']} />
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
