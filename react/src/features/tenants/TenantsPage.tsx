import { useState } from 'react'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { ErrorMessage } from '@/components/ui/error-message'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { usePermission } from '@/lib/permissions'
import { TenantTier, tierLabel, useSetTenantActive, useTenants, type Tenant } from './api'
import { ConnectionStringDialog } from './ConnectionStringDialog'
import { CreateTenantDialog } from './CreateTenantDialog'

/** Host administrators' list of tenants, with their tier and state. */
export function TenantsPage() {
  const canManage = usePermission('WellStrap.Tenants.Manage')
  const tenants = useTenants()
  const setActive = useSetTenantActive()

  const [creating, setCreating] = useState(false)
  const [deactivating, setDeactivating] = useState<Tenant | null>(null)
  const [changingConnection, setChangingConnection] = useState<Tenant | null>(null)

  return (
    <div>
      <div className="mb-6 flex items-center justify-between">
        <h1 className="text-2xl font-semibold">Tenants</h1>
        {canManage && <Button onClick={() => setCreating(true)}>New tenant</Button>}
      </div>

      <div className="mb-4 space-y-2">
        <ErrorMessage error={tenants.error} />
        <ErrorMessage error={setActive.error} />
      </div>

      {tenants.isPending && <p role="status" className="text-sm text-slate-500">Loading tenants…</p>}

      {tenants.data?.length === 0 && <p className="text-sm text-slate-600">No tenants yet.</p>}

      {tenants.data && tenants.data.length > 0 && (
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>Name</TableHead>
              <TableHead>Tier</TableHead>
              <TableHead>Time zone</TableHead>
              <TableHead>State</TableHead>
              <TableHead>Connection string</TableHead>
              {canManage && <TableHead className="text-right">Actions</TableHead>}
            </TableRow>
          </TableHeader>
          <TableBody>
            {tenants.data.map((tenant) => (
              <TableRow key={tenant.id}>
                <TableCell className="font-medium">{tenant.name}</TableCell>
                <TableCell>
                  <Badge variant={tenant.tier === TenantTier.Dedicated ? 'info' : 'neutral'}>
                    {tierLabel[tenant.tier]}
                  </Badge>
                </TableCell>
                <TableCell className="whitespace-nowrap">
                  {tenant.timeZone ? (
                    (tenant.timeZoneDisplay ?? tenant.timeZone)
                  ) : (
                    <span className="text-slate-500">Not set: the server's{tenant.serverTimeZone ? `, ${tenant.serverTimeZone}` : ''}</span>
                  )}
                </TableCell>
                <TableCell>
                  <Badge variant={tenant.isActive ? 'success' : 'muted'}>
                    {tenant.isActive ? 'Active' : 'Inactive'}
                  </Badge>
                </TableCell>
                <TableCell className="max-w-xs truncate font-mono text-xs text-slate-600">
                  {tenant.maskedConnectionString}
                </TableCell>
                {canManage && (
                  <TableCell className="space-x-2 text-right whitespace-nowrap">
                    {tenant.tier === TenantTier.Dedicated && (
                      <Button variant="outline" size="sm" onClick={() => setChangingConnection(tenant)}>
                        Change connection string
                      </Button>
                    )}
                    {tenant.isActive ? (
                      <Button variant="outline" size="sm" onClick={() => setDeactivating(tenant)}>
                        Deactivate
                      </Button>
                    ) : (
                      <Button
                        variant="outline"
                        size="sm"
                        disabled={setActive.isPending}
                        onClick={() => setActive.mutate({ id: tenant.id, isActive: true })}
                      >
                        Activate
                      </Button>
                    )}
                  </TableCell>
                )}
              </TableRow>
            ))}
          </TableBody>
        </Table>
      )}

      <CreateTenantDialog open={creating} onOpenChange={setCreating} />

      {changingConnection && (
        <ConnectionStringDialog
          tenant={changingConnection}
          open
          onOpenChange={(open) => !open && setChangingConnection(null)}
        />
      )}

      <Dialog open={deactivating !== null} onOpenChange={(open) => !open && setDeactivating(null)}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>Deactivate tenant</DialogTitle>
            <DialogDescription>
              Deactivate <strong>{deactivating?.name}</strong>? Its users will not be able to sign in or use WellStrap
              until it is activated again. No data is deleted.
            </DialogDescription>
          </DialogHeader>
          <DialogFooter>
            <Button variant="outline" onClick={() => setDeactivating(null)}>
              Cancel
            </Button>
            <Button
              variant="destructive"
              disabled={setActive.isPending}
              onClick={() =>
                deactivating &&
                setActive.mutate({ id: deactivating.id, isActive: false }, { onSettled: () => setDeactivating(null) })
              }
            >
              Deactivate
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </div>
  )
}
