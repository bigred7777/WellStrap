import { useState } from 'react'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { ConfirmDialog } from '@/components/ui/confirm-dialog'
import { ErrorMessage } from '@/components/ui/error-message'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { useDeleteOperator, useOperators, type Operator } from './api'
import { OperatorDialog } from './OperatorDialog'

/** The companies whose leases and wells this tenant keeps. */
export function OperatorsPage() {
  const operators = useOperators()
  const remove = useDeleteOperator()
  const [editing, setEditing] = useState<Operator | 'new' | null>(null)
  const [deleting, setDeleting] = useState<Operator | null>(null)

  return (
    <div>
      <div className="mb-6 flex items-center justify-between">
        <h1 className="text-2xl font-semibold">Operators</h1>
        <Button onClick={() => setEditing('new')}>New operator</Button>
      </div>

      <ErrorMessage error={operators.error} />
      {operators.isPending && <p role="status" className="text-sm text-slate-500">Loading operators…</p>}
      {operators.data?.length === 0 && <p className="text-sm text-slate-600">No operators yet.</p>}

      {operators.data && operators.data.length > 0 && (
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>Name</TableHead>
              <TableHead>State</TableHead>
              <TableHead className="text-right">Actions</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {operators.data.map((operator) => (
              <TableRow key={operator.id}>
                <TableCell className="font-medium">{operator.name}</TableCell>
                <TableCell>
                  <Badge variant={operator.isActive ? 'success' : 'muted'}>{operator.isActive ? 'Active' : 'Inactive'}</Badge>
                </TableCell>
                <TableCell className="space-x-2 text-right">
                  <Button variant="outline" size="sm" onClick={() => setEditing(operator)}>
                    Edit
                  </Button>
                  <Button
                    variant="outline"
                    size="sm"
                    aria-label={`Delete ${operator.name}`}
                    onClick={() => {
                      remove.reset()
                      setDeleting(operator)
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

      {editing !== null && (
        <OperatorDialog
          key={editing === 'new' ? 'new' : editing.id}
          operator={editing === 'new' ? undefined : editing}
          onClose={() => setEditing(null)}
        />
      )}

      {deleting && (
        <ConfirmDialog
          title={`Delete ${deleting.name}?`}
          description="An operator that has leases or batteries cannot be deleted."
          confirmLabel="Delete operator"
          error={remove.error}
          busy={remove.isPending}
          onConfirm={() => remove.mutate(deleting.id, { onSuccess: () => setDeleting(null) })}
          onClose={() => setDeleting(null)}
        />
      )}
    </div>
  )
}
