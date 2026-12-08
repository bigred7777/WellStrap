import { useState, type FormEvent } from 'react'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { ErrorMessage } from '@/components/ui/error-message'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { terms } from '@/lib/terms'
import { useDeleteWell } from './api'

interface Props {
  wellId: string
  /** The well's name as the page heading shows it. It must be typed to confirm. */
  name: string
  onDeleted: () => void
  onClose: () => void
}

/** Deleting a well takes its wellbores, completions and history with it, so the name has to be typed first. */
export function DeleteWellDialog({ wellId, name, onDeleted, onClose }: Props) {
  const [typed, setTyped] = useState('')
  const remove = useDeleteWell()
  const matches = typed.trim().toLowerCase() === name.toLowerCase()

  function submit(event: FormEvent) {
    event.preventDefault()
    if (matches) {
      remove.mutate(wellId, { onSuccess: onDeleted })
    }
  }

  return (
    <Dialog open onOpenChange={(open) => !open && onClose()}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Delete {name}?</DialogTitle>
          <DialogDescription>
            This deletes the well with its wellbores, {terms.completions.toLowerCase()} and their history. It cannot be undone from
            this screen.
          </DialogDescription>
        </DialogHeader>
        <form onSubmit={submit} className="space-y-4">
          <div>
            <Label htmlFor="delete-well-name">Type the well&rsquo;s name to confirm</Label>
            <Input id="delete-well-name" autoComplete="off" placeholder={name} value={typed} onChange={(e) => setTyped(e.target.value)} />
          </div>
          <ErrorMessage error={remove.error} />
          <DialogFooter>
            <Button variant="outline" onClick={onClose}>
              Cancel
            </Button>
            <Button type="submit" variant="destructive" disabled={!matches || remove.isPending}>
              Delete well
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
