import { useState, type FormEvent } from 'react'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { ConfirmDialog } from '@/components/ui/confirm-dialog'
import { Dialog, DialogContent, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { ErrorMessage } from '@/components/ui/error-message'
import { FieldError, FormError } from '@/components/ui/field-error'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { cn } from '@/lib/utils'
import { useDeleteDrillingOperation, useDrillingOperations, useSaveDrillingOperation, type DrillingOperation } from './drillingOperations'

/** What a rig's hours go on. Each line of a drilling day's time log names one of these. */
export function DrillingOperationsPage() {
  const items = useDrillingOperations()
  const remove = useDeleteDrillingOperation()
  const [editing, setEditing] = useState<DrillingOperation | 'new' | null>(null)
  const [deleting, setDeleting] = useState<DrillingOperation | null>(null)
  // A new operation goes after the last, wherever that one was put.
  const nextOrder = Math.max(0, ...(items.data ?? []).map((x) => x.sortOrder)) + 10

  return (
    <div>
      <div className="mb-6 flex items-center justify-between">
        <div>
          <h1 className="text-2xl font-semibold">Drilling operations</h1>
          <p className="mt-1 text-sm text-slate-600">What a rig&rsquo;s hours go on. A line of a drilling day&rsquo;s time log names one of these.</p>
        </div>
        <Button onClick={() => setEditing('new')}>New operation</Button>
      </div>

      <ErrorMessage error={items.error} />
      {items.isPending && <p role="status" className="text-sm text-slate-500">Loading drilling operations…</p>}
      {items.data?.length === 0 && <p className="text-sm text-slate-600">No drilling operations yet.</p>}

      {items.data && items.data.length > 0 && (
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>Name</TableHead>
              <TableHead>Code</TableHead>
              <TableHead>State</TableHead>
              <TableHead className="text-right">Actions</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {items.data.map((item) => (
              <TableRow key={item.id} className={cn(!item.isActive && 'text-slate-400')}>
                <TableCell className="font-medium">{item.name}</TableCell>
                <TableCell className="tabular-nums">{item.code}</TableCell>
                <TableCell>
                  <Badge variant={item.isActive ? 'success' : 'muted'}>{item.isActive ? 'Active' : 'Inactive'}</Badge>
                </TableCell>
                <TableCell className="space-x-2 text-right">
                  <Button variant="outline" size="sm" onClick={() => setEditing(item)}>
                    Edit
                  </Button>
                  {!item.inUse && (
                    <Button
                      variant="outline"
                      size="sm"
                      aria-label={`Delete ${item.name}`}
                      onClick={() => {
                        remove.reset()
                        setDeleting(item)
                      }}
                    >
                      Delete
                    </Button>
                  )}
                </TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      )}

      {editing !== null && (
        <OperationDialog
          key={editing === 'new' ? 'new' : editing.id}
          item={editing === 'new' ? undefined : editing}
          sortOrder={editing === 'new' ? nextOrder : editing.sortOrder}
          onClose={() => setEditing(null)}
        />
      )}

      {deleting && (
        <ConfirmDialog
          title={`Delete ${deleting.name}?`}
          description="The operation is removed from the list. One that is on a time log cannot be deleted; it can be made inactive, which takes it out of the choices for new lines."
          confirmLabel="Delete operation"
          error={remove.error}
          busy={remove.isPending}
          onConfirm={() => remove.mutate(deleting.id, { onSuccess: () => setDeleting(null) })}
          onClose={() => setDeleting(null)}
        />
      )}
    </div>
  )
}

function OperationDialog({ item, sortOrder, onClose }: { item?: DrillingOperation; sortOrder: number; onClose: () => void }) {
  const [name, setName] = useState(item?.name ?? '')
  const [code, setCode] = useState(item?.code ?? '')
  const [isActive, setIsActive] = useState(item?.isActive ?? true)
  const save = useSaveDrillingOperation()

  function submit(event: FormEvent) {
    event.preventDefault()
    save.mutate({ id: item?.id, name: name.trim(), code: code.trim() || null, isActive, sortOrder }, { onSuccess: onClose })
  }

  return (
    <Dialog open onOpenChange={(open) => !open && onClose()}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{item ? `Edit ${item.name}` : 'New operation'}</DialogTitle>
        </DialogHeader>
        <form onSubmit={submit} className="space-y-4">
          <div>
            <Label htmlFor="operation-name">Name</Label>
            <Input id="operation-name" required maxLength={60} value={name} onChange={(e) => setName(e.target.value)} />
            <FieldError error={save.error} field="name" />
          </div>
          <div>
            <Label htmlFor="operation-code">Code</Label>
            <Input id="operation-code" maxLength={10} value={code} onChange={(e) => setCode(e.target.value)} />
          </div>
          <label className="flex items-center gap-2 text-sm text-slate-700">
            <input type="checkbox" className="size-4 rounded border-slate-300" checked={isActive} onChange={(e) => setIsActive(e.target.checked)} />
            Active
          </label>
          <FormError error={save.error} fields={['name']} />
          <DialogFooter>
            <Button variant="outline" onClick={onClose}>
              Cancel
            </Button>
            <Button type="submit" disabled={save.isPending}>
              Save
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
