import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { ConfirmDialog } from '@/components/ui/confirm-dialog'
import { ErrorMessage } from '@/components/ui/error-message'
import { Label } from '@/components/ui/label'
import { Select } from '@/components/ui/select'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { useDeleteLease, useLeases, useOperators, type Lease } from './api'
import { LeaseDialog } from './LeaseDialog'

export function LeasesPage() {
  const [operatorId, setOperatorId] = useState('')
  const operators = useOperators()
  const leases = useLeases(operatorId || undefined)
  const remove = useDeleteLease()
  const [editing, setEditing] = useState<Lease | 'new' | null>(null)
  const [deleting, setDeleting] = useState<Lease | null>(null)

  return (
    <div>
      <div className="mb-6 flex items-center justify-between">
        <h1 className="text-2xl font-semibold">Leases</h1>
        <Button onClick={() => setEditing('new')} disabled={!operators.data?.length}>
          New lease
        </Button>
      </div>

      <div className="mb-4 max-w-xs">
        <Label htmlFor="lease-filter-operator">Operator</Label>
        <Select id="lease-filter-operator" value={operatorId} onChange={(e) => setOperatorId(e.target.value)}>
          <option value="">All operators</option>
          {operators.data?.map((x) => (
            <option key={x.id} value={x.id}>
              {x.name}
            </option>
          ))}
        </Select>
      </div>

      <ErrorMessage error={leases.error ?? operators.error} />
      {leases.isPending && <p role="status" className="text-sm text-slate-500">Loading leases…</p>}
      {leases.data?.length === 0 && <p className="text-sm text-slate-600">No leases yet.</p>}

      {leases.data && leases.data.length > 0 && (
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>Lease</TableHead>
              <TableHead>Operator</TableHead>
              <TableHead>Regulatory ID</TableHead>
              <TableHead className="text-right">Wells</TableHead>
              <TableHead className="text-right">Actions</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {leases.data.map((lease) => (
              <TableRow key={lease.id}>
                <TableCell className="font-medium">{lease.name}</TableCell>
                <TableCell>{lease.operatorName}</TableCell>
                <TableCell>{lease.regulatoryId}</TableCell>
                <TableCell className="text-right tabular-nums">{lease.wellCount}</TableCell>
                <TableCell className="space-x-2 text-right">
                  <Button variant="outline" size="sm" onClick={() => setEditing(lease)}>
                    Edit
                  </Button>
                  <Button
                    variant="outline"
                    size="sm"
                    aria-label={`Delete ${lease.name}`}
                    onClick={() => {
                      remove.reset()
                      setDeleting(lease)
                    }}
                  >
                    Delete
                  </Button>
                </TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      )}

      {editing !== null && operators.data && (
        <LeaseDialog
          key={editing === 'new' ? 'new' : editing.id}
          lease={editing === 'new' ? undefined : editing}
          operators={operators.data}
          defaultOperatorId={operatorId || undefined}
          onClose={() => setEditing(null)}
        />
      )}

      {deleting && (
        <ConfirmDialog
          title={`Delete ${deleting.name}?`}
          description="A lease that has wells cannot be deleted."
          confirmLabel="Delete lease"
          error={remove.error}
          busy={remove.isPending}
          onConfirm={() => remove.mutate(deleting.id, { onSuccess: () => setDeleting(null) })}
          onClose={() => setDeleting(null)}
        />
      )}
    </div>
  )
}
