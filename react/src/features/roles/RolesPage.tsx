import { useState } from 'react'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { ErrorMessage } from '@/components/ui/error-message'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { usePermission } from '@/lib/permissions'
import { useDeleteRole, useRoles, type Role } from './api'
import { PermissionsDialog } from './PermissionsDialog'
import { RoleDialog } from './RoleDialog'

/** A tenant's roles and what each one is allowed to do. */
export function RolesPage() {
  const canCreate = usePermission('AbpIdentity.Roles.Create')
  const canUpdate = usePermission('AbpIdentity.Roles.Update')
  const canDelete = usePermission('AbpIdentity.Roles.Delete')
  const canManagePermissions = usePermission('AbpIdentity.Roles.ManagePermissions')
  const hasActions = canUpdate || canDelete || canManagePermissions

  const roles = useRoles()
  const deleteRole = useDeleteRole()

  /** `'new'` while creating, a role while editing, `null` when closed. */
  const [editing, setEditing] = useState<Role | 'new' | null>(null)
  const [deleting, setDeleting] = useState<Role | null>(null)
  const [permissionsFor, setPermissionsFor] = useState<Role | null>(null)

  return (
    <div>
      <div className="mb-6 flex items-center justify-between">
        <h1 className="text-2xl font-semibold">Roles</h1>
        {canCreate && <Button onClick={() => setEditing('new')}>New role</Button>}
      </div>

      <div className="mb-4 space-y-2">
        <ErrorMessage error={roles.error} />
        <ErrorMessage error={deleteRole.error} />
      </div>

      {roles.isPending && <p role="status" className="text-sm text-slate-500">Loading roles…</p>}

      {roles.data?.length === 0 && <p className="text-sm text-slate-600">No roles yet.</p>}

      {roles.data && roles.data.length > 0 && (
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>Name</TableHead>
              <TableHead>Kind</TableHead>
              {hasActions && <TableHead className="text-right">Actions</TableHead>}
            </TableRow>
          </TableHeader>
          <TableBody>
            {roles.data.map((role) => (
              <TableRow key={role.id}>
                <TableCell className="font-medium">{role.name}</TableCell>
                <TableCell className="space-x-1">
                  {role.isStatic && <Badge variant="neutral">Built-in</Badge>}
                  {role.isDefault && <Badge variant="info">Default</Badge>}
                </TableCell>
                {hasActions && (
                  <TableCell className="space-x-2 text-right whitespace-nowrap">
                    {canManagePermissions && (
                      <Button variant="outline" size="sm" onClick={() => setPermissionsFor(role)}>
                        Permissions
                      </Button>
                    )}
                    {canUpdate && (
                      <Button variant="outline" size="sm" onClick={() => setEditing(role)}>
                        Edit
                      </Button>
                    )}
                    {canDelete && !role.isStatic && (
                      <Button variant="outline" size="sm" onClick={() => setDeleting(role)}>
                        Delete
                      </Button>
                    )}
                  </TableCell>
                )}
              </TableRow>
            ))}
          </TableBody>
        </Table>
      )}

      {editing !== null && (
        <RoleDialog
          key={editing === 'new' ? 'new' : editing.id}
          role={editing === 'new' ? undefined : editing}
          open
          onOpenChange={(open) => !open && setEditing(null)}
        />
      )}

      {permissionsFor && (
        <PermissionsDialog
          key={permissionsFor.id}
          roleName={permissionsFor.name}
          open
          onOpenChange={(open) => !open && setPermissionsFor(null)}
        />
      )}

      <Dialog open={deleting !== null} onOpenChange={(open) => !open && setDeleting(null)}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>Delete role</DialogTitle>
            <DialogDescription>
              Delete the role <strong>{deleting?.name}</strong>? Users who hold it lose the permissions it gave them.
              This cannot be undone.
            </DialogDescription>
          </DialogHeader>
          <DialogFooter>
            <Button variant="outline" onClick={() => setDeleting(null)}>
              Cancel
            </Button>
            <Button
              variant="destructive"
              disabled={deleteRole.isPending}
              onClick={() => deleting && deleteRole.mutate(deleting.id, { onSettled: () => setDeleting(null) })}
            >
              Delete role
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </div>
  )
}
