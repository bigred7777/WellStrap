import { useState, type FormEvent } from 'react'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { FormError } from '@/components/ui/field-error'
import { TextField } from '@/components/ui/form-fields'
import { formatDate, todayIso } from '../format'
import { usePullString, type TubularString } from './api'

interface Props {
  wellId: string
  string: TubularString
  onClose: () => void
}

/** Records the day a string came out of the hole. The string and its components stay on record. */
export function PullStringDialog({ wellId, string, onClose }: Props) {
  const [pulledDate, setPulledDate] = useState(todayIso())
  const pull = usePullString(wellId)

  function submit(event: FormEvent) {
    event.preventDefault()
    pull.mutate({ stringId: string.id, pulledDate }, { onSuccess: onClose })
  }

  return (
    <Dialog open onOpenChange={(open) => !open && onClose()}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Pull {string.stringType.name.toLowerCase()}</DialogTitle>
          <DialogDescription>
            Run {formatDate(string.runDate)}. The string stays on record with its components, marked as pulled.
          </DialogDescription>
        </DialogHeader>
        <form onSubmit={submit} className="space-y-4">
          <TextField
            id="pull-date"
            label="Date pulled"
            type="date"
            required
            min={string.runDate}
            max={todayIso()}
            value={pulledDate}
            onChange={setPulledDate}
            error={pull.error}
            field="pulledDate"
          />
          <FormError error={pull.error} fields={['pulledDate']} />
          <DialogFooter>
            <Button variant="outline" onClick={onClose}>
              Cancel
            </Button>
            <Button type="submit" disabled={pull.isPending}>
              Pull string
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
