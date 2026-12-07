import { useEffect, useMemo, useState } from 'react'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { ErrorMessage } from '@/components/ui/error-message'
import { useRolePermissions, useSaveRolePermissions, type Permission, type PermissionGroup } from './api'

interface Props {
  roleName: string
  open: boolean
  onOpenChange: (open: boolean) => void
}

/** Grants and revokes a role's permissions. Only the permissions that changed are sent on save. */
export function PermissionsDialog({ roleName, open, onOpenChange }: Props) {
  const groups = useRolePermissions(roleName)
  const save = useSaveRolePermissions(roleName)
  const [granted, setGranted] = useState<Record<string, boolean>>({})

  const all = useMemo(() => groups.data?.flatMap((g) => g.permissions) ?? [], [groups.data])

  useEffect(() => {
    setGranted(Object.fromEntries(all.map((p) => [p.name, p.isGranted])))
  }, [all])

  function toggle(permission: Permission, value: boolean) {
    setGranted((current) => {
      const next = { ...current, [permission.name]: value }

      if (value) {
        // A permission does nothing without the one it sits under, so its ancestors are granted too.
        for (let parent = parentOf(permission); parent; parent = parentOf(parent)) {
          next[parent.name] = true
        }
      } else {
        // Revoking a permission revokes everything under it.
        for (const descendant of descendantsOf(permission)) {
          next[descendant.name] = false
        }
      }

      return next
    })
  }

  function parentOf(permission: Permission) {
    return all.find((p) => p.name === permission.parentName)
  }

  function descendantsOf(permission: Permission): Permission[] {
    const children = all.filter((p) => p.parentName === permission.name)
    return children.flatMap((child) => [child, ...descendantsOf(child)])
  }

  function submit() {
    const changed = all
      .filter((p) => granted[p.name] !== undefined && granted[p.name] !== p.isGranted)
      .map((p) => ({ name: p.name, isGranted: granted[p.name] }))

    if (changed.length === 0) {
      onOpenChange(false)
      return
    }

    save.mutate(changed, { onSuccess: () => onOpenChange(false) })
  }

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="max-w-2xl">
        <DialogHeader>
          <DialogTitle>Permissions</DialogTitle>
          <DialogDescription>
            What users with the role <strong>{roleName}</strong> are allowed to do.
          </DialogDescription>
        </DialogHeader>

        {groups.isPending && <p role="status" className="text-sm text-slate-500">Loading permissions…</p>}
        <ErrorMessage error={groups.error} />

        <div className="space-y-5">
          {groups.data?.map((group) => (
            <PermissionGroupFields key={group.name} group={group} granted={granted} onToggle={toggle} />
          ))}
        </div>

        <div className="mt-4">
          <ErrorMessage error={save.error} />
        </div>

        <DialogFooter>
          <Button variant="outline" onClick={() => onOpenChange(false)}>
            Cancel
          </Button>
          <Button disabled={save.isPending || !groups.data} onClick={submit}>
            {save.isPending ? 'Saving…' : 'Save'}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}

interface FieldsProps {
  group: PermissionGroup
  granted: Record<string, boolean>
  onToggle: (permission: Permission, value: boolean) => void
}

function PermissionGroupFields({ group, granted, onToggle }: FieldsProps) {
  const names = new Set(group.permissions.map((p) => p.name))
  // Top level: no parent, or a parent that is not in this group.
  const roots = group.permissions.filter((p) => !p.parentName || !names.has(p.parentName))

  return (
    <fieldset>
      <legend className="mb-2 text-sm font-semibold text-slate-900">{group.displayName}</legend>
      <PermissionList permissions={roots} group={group} granted={granted} onToggle={onToggle} />
    </fieldset>
  )
}

function PermissionList({ permissions, group, granted, onToggle }: FieldsProps & { permissions: Permission[] }) {
  return (
    <ul className="space-y-1">
      {permissions.map((permission) => {
        const children = group.permissions.filter((p) => p.parentName === permission.name)
        return (
          <li key={permission.name}>
            <label className="flex items-center gap-2 text-sm text-slate-700">
              <input
                type="checkbox"
                className="size-4 rounded border-slate-300"
                checked={granted[permission.name] ?? false}
                onChange={(e) => onToggle(permission, e.target.checked)}
              />
              {permission.displayName}
            </label>
            {children.length > 0 && (
              <div className="mt-1 ml-6">
                <PermissionList permissions={children} group={group} granted={granted} onToggle={onToggle} />
              </div>
            )}
          </li>
        )
      })}
    </ul>
  )
}
