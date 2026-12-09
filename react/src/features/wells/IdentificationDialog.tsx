import { useState, type FormEvent } from 'react'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { FormError } from '@/components/ui/field-error'
import { useUpdateWell, type WellOverview } from './api'
import { formToWell, WellFormFields, wellToForm } from './WellFormFields'
import { wellName } from './format'
import { LeaveAccessDialog } from './LeaveAccessDialog'

export function IdentificationDialog({ well, onClose }: { well: WellOverview; onClose: () => void }) {
  const [form, setForm] = useState(wellToForm(well))
  const save = useUpdateWell(well.id)

  function submit(event: FormEvent) {
    event.preventDefault()
    save.mutate(formToWell(form), { onSuccess: onClose })
  }

  return (
    <Dialog open onOpenChange={(open) => !open && onClose()}>
      <DialogContent className="max-w-2xl">
        <DialogHeader>
          <DialogTitle>Edit identification</DialogTitle>
        </DialogHeader>
        <form onSubmit={submit} className="space-y-4">
          <WellFormFields idPrefix="well" value={form} onChange={setForm} error={save.error} keepGroupId={well.wellGroupId} />
          <FormError error={save.error} fields={['wellNumber', 'apiNumber', 'state']} />
          <DialogFooter>
            <Button variant="outline" onClick={onClose}>
              Cancel
            </Button>
            <Button type="submit" disabled={save.isPending}>
              Save
            </Button>
          </DialogFooter>
        </form>
        <LeaveAccessDialog mutation={save} wellName={wellName(well.lease.name, well.wellNumber)} />
      </DialogContent>
    </Dialog>
  )
}
