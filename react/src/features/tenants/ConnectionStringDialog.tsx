import { useState, type FormEvent } from 'react'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { ErrorMessage } from '@/components/ui/error-message'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { useUpdateConnectionString, type Tenant } from './api'
import { ConnectionTest } from './ConnectionTest'

interface Props {
  tenant: Tenant
  open: boolean
  onOpenChange: (open: boolean) => void
}

/**
 * Replaces a dedicated tenant's connection string, for example after a
 * password change. The saved one is never loaded into the input: the server
 * does not send it, and it must not be shown.
 */
export function ConnectionStringDialog({ tenant, open, onOpenChange }: Props) {
  const [connectionString, setConnectionString] = useState('')
  const update = useUpdateConnectionString()

  function close() {
    setConnectionString('')
    update.reset()
    onOpenChange(false)
  }

  function submit(event: FormEvent) {
    event.preventDefault()
    update.mutate({ id: tenant.id, connectionString: connectionString.trim() }, { onSuccess: close })
  }

  return (
    <Dialog open={open} onOpenChange={(next) => (next ? onOpenChange(true) : close())}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Change connection string</DialogTitle>
          <DialogDescription>
            For tenant <strong>{tenant.name}</strong>. The new connection string is tested before it is saved. It must
            point at the tenant's existing database; no data is moved.
          </DialogDescription>
        </DialogHeader>

        <form onSubmit={submit} className="space-y-4">
          <div>
            <Label htmlFor="new-connection-string">New connection string</Label>
            <Input
              id="new-connection-string"
              required
              maxLength={1024}
              autoComplete="off"
              value={connectionString}
              onChange={(e) => setConnectionString(e.target.value)}
            />
            <ConnectionTest connectionString={connectionString} />
          </div>

          <ErrorMessage error={update.error} />

          <DialogFooter>
            <Button variant="outline" onClick={close}>
              Cancel
            </Button>
            <Button type="submit" disabled={update.isPending}>
              {update.isPending ? 'Saving…' : 'Save'}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
