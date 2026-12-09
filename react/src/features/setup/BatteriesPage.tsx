import { Link } from '@tanstack/react-router'
import { useState } from 'react'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { ConfirmDialog } from '@/components/ui/confirm-dialog'
import { ErrorMessage } from '@/components/ui/error-message'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { useBatteries, useDeleteBattery, useOperators, type Battery } from './api'
import { BatteryDialog } from './BatteryDialog'

/** Batteries. Each one's name opens its tanks, strap tables and meters. */
export function BatteriesPage() {
  const batteries = useBatteries()
  const operators = useOperators()
  const remove = useDeleteBattery()
  const [showInactive, setShowInactive] = useState(false)
  const [editing, setEditing] = useState<Battery | 'new' | null>(null)
  const [deleting, setDeleting] = useState<Battery | null>(null)

  const shown = batteries.data?.filter((x) => showInactive || x.isActive) ?? []

  return (
    <div>
      <div className="mb-6 flex items-center justify-between">
        <h1 className="text-2xl font-semibold">Batteries</h1>
        <Button onClick={() => setEditing('new')} disabled={!operators.data?.length}>
          New battery
        </Button>
      </div>

      <label className="mb-4 flex items-center gap-2 text-sm text-slate-700">
        <input
          type="checkbox"
          className="size-4 rounded border-slate-300"
          checked={showInactive}
          onChange={(e) => setShowInactive(e.target.checked)}
        />
        Show inactive
      </label>

      <ErrorMessage error={batteries.error ?? operators.error} />
      {batteries.isPending && <p role="status" className="text-sm text-slate-500">Loading batteries…</p>}
      {batteries.data && shown.length === 0 && <p className="text-sm text-slate-600">No batteries to show.</p>}

      {shown.length > 0 && (
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>Battery</TableHead>
              <TableHead>Operator</TableHead>
              <TableHead>Route</TableHead>
              <TableHead>State</TableHead>
              <TableHead className="text-right">Actions</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {shown.map((battery) => (
              <TableRow key={battery.id}>
                <TableCell className="font-medium">
                  <Link
                    to="/setup/batteries/$batteryId"
                    params={{ batteryId: battery.id }}
                    className="text-brand-700 underline-offset-2 hover:underline"
                    title="Tanks, strap tables and meters"
                  >
                    {battery.name}
                  </Link>
                </TableCell>
                <TableCell>{battery.operatorName}</TableCell>
                <TableCell>{battery.routeName ?? ''}</TableCell>
                <TableCell>
                  <Badge variant={battery.isActive ? 'success' : 'muted'}>{battery.isActive ? 'Active' : 'Inactive'}</Badge>
                </TableCell>
                <TableCell className="space-x-2 text-right">
                  <Button variant="outline" size="sm" aria-label={`Edit ${battery.name}`} onClick={() => setEditing(battery)}>
                    Edit
                  </Button>
                  <Button
                    variant="outline"
                    size="sm"
                    aria-label={`Delete ${battery.name}`}
                    onClick={() => {
                      remove.reset()
                      setDeleting(battery)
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
        <BatteryDialog
          key={editing === 'new' ? 'new' : editing.id}
          battery={editing === 'new' ? undefined : editing}
          operators={operators.data}
          onClose={() => setEditing(null)}
        />
      )}

      {deleting && (
        <ConfirmDialog
          title={`Delete ${deleting.name}?`}
          description="A battery that any well has used cannot be deleted. Make it inactive instead."
          confirmLabel="Delete battery"
          error={remove.error}
          busy={remove.isPending}
          onConfirm={() => remove.mutate(deleting.id, { onSuccess: () => setDeleting(null) })}
          onClose={() => setDeleting(null)}
        />
      )}
    </div>
  )
}
