import { useState, type FormEvent } from 'react'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { ErrorMessage } from '@/components/ui/error-message'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { useSaveRole, type Role } from './api'

interface Props {
  /** The role to edit. Leave out to create a new role. */
  role?: Role
  open: boolean
  onOpenChange: (open: boolean) => void
}

export function RoleDialog({ role, open, onOpenChange }: Props) {
  const [name, setName] = useState(role?.name ?? '')
  const [isDefault, setIsDefault] = useState(role?.isDefault ?? false)
  const save = useSaveRole()

  function submit(event: FormEvent) {
    event.preventDefault()
    save.mutate(
      {
        id: role?.id,
        name: name.trim(),
        isDefault,
        isPublic: role?.isPublic ?? true,
        concurrencyStamp: role?.concurrencyStamp,
      },
      { onSuccess: () => onOpenChange(false) },
    )
  }

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{role ? `Edit ${role.name}` : 'New role'}</DialogTitle>
        </DialogHeader>

        <form onSubmit={submit} className="space-y-4">
          <div>
            <Label htmlFor="role-name">Name</Label>
            <Input
              id="role-name"
              required
              maxLength={256}
              disabled={role?.isStatic}
              aria-describedby={role?.isStatic ? 'role-name-help' : undefined}
              value={name}
              onChange={(e) => setName(e.target.value)}
            />
            {role?.isStatic && (
              <p id="role-name-help" className="mt-1 text-xs text-slate-500">
                This is a built-in role, so its name cannot be changed.
              </p>
            )}
          </div>

          <label className="flex items-center gap-2 text-sm text-slate-700">
            <input
              type="checkbox"
              className="size-4 rounded border-slate-300"
              checked={isDefault}
              onChange={(e) => setIsDefault(e.target.checked)}
            />
            Give this role to new users
          </label>

          <ErrorMessage error={save.error} />

          <DialogFooter>
            <Button variant="outline" onClick={() => onOpenChange(false)}>
              Cancel
            </Button>
            <Button type="submit" disabled={save.isPending}>
              {save.isPending ? 'Saving…' : 'Save'}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
