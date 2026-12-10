import { useState, type FormEvent } from 'react'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { FormError } from '@/components/ui/field-error'
import { TextField } from '@/components/ui/form-fields'
import { useSaveWellboreLocation, type Wellbore } from './api'

interface Props {
  wellId: string
  wellbore: Wellbore
  onClose: () => void
}

const orNull = (text: string) => (text.trim() === '' ? null : text.trim())

/**
 * How to find a wellbore, for someone who works in the field and may not edit the well. Only these
 * two things are sent; the rest of the wellbore is out of this dialog's reach.
 */
export function LocationDialog({ wellId, wellbore, onClose }: Props) {
  const [generalLocation, setGeneralLocation] = useState(wellbore.generalLocation ?? '')
  const [drivingDirections, setDrivingDirections] = useState(wellbore.drivingDirections ?? '')
  const save = useSaveWellboreLocation(wellId)

  function submit(event: FormEvent) {
    event.preventDefault()
    save.mutate(
      { wellboreId: wellbore.id, generalLocation: orNull(generalLocation), drivingDirections: orNull(drivingDirections) },
      { onSuccess: onClose },
    )
  }

  return (
    <Dialog open onOpenChange={(open) => !open && onClose()}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Location · Wellbore {wellbore.number}</DialogTitle>
          <DialogDescription>How to find the well. Everything else about the wellbore is changed by someone who may edit wells.</DialogDescription>
        </DialogHeader>
        <form onSubmit={submit} className="space-y-4">
          <TextField id="location-general" label="General location" maxLength={256} value={generalLocation} onChange={setGeneralLocation} error={save.error} field="generalLocation" />
          <TextField
            id="location-directions"
            label="Driving directions"
            maxLength={4000}
            value={drivingDirections}
            onChange={setDrivingDirections}
            error={save.error}
            field="drivingDirections"
          />
          <FormError error={save.error} fields={['generalLocation', 'drivingDirections']} />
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
