import { useNavigate } from '@tanstack/react-router'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'

interface Props {
  /** A change to a well, as the hooks in this feature's api return it. */
  mutation: { leavesAccess: boolean; isPending: boolean; reset: () => void; saveAndLeave: (onSaved: () => void) => void }
  wellName: string
}

/**
 * Shown when the server refused a change because it would take the well out of the user's own
 * access. Such a change is true history, so it may be saved; the user is asked first, and taken
 * back to the list afterwards, since the well's pages are no longer theirs to open.
 */
export function LeaveAccessDialog({ mutation, wellName }: Props) {
  const navigate = useNavigate()
  if (!mutation.leavesAccess) {
    return null
  }

  return (
    <Dialog open onOpenChange={(open) => !open && mutation.reset()}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>The well will leave your access</DialogTitle>
          <DialogDescription>
            After this change {wellName} will no longer be in your access. You will no longer see it. Save anyway?
          </DialogDescription>
        </DialogHeader>
        <DialogFooter>
          <Button variant="outline" onClick={() => mutation.reset()}>
            Go back
          </Button>
          <Button disabled={mutation.isPending} onClick={() => mutation.saveAndLeave(() => void navigate({ to: '/wells' }))}>
            Save and leave
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
