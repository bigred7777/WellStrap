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
import { Select } from '@/components/ui/select'
import { drillingClassLabels } from '@/features/wells/events/drilling/api'
import { cn } from '@/lib/utils'
import { useDeleteExpenseItem, useExpenseItems, useSaveExpenseItem, type ExpenseItem } from './jobCostLists'

/** What a job's costs are for. Each line of cost names one of these. */
export function ExpenseItemsPage() {
  const items = useExpenseItems(true)
  const remove = useDeleteExpenseItem()
  const [editing, setEditing] = useState<ExpenseItem | 'new' | null>(null)
  const [deleting, setDeleting] = useState<ExpenseItem | null>(null)
  // A new item goes after the last, wherever that one was put.
  const nextOrder = Math.max(0, ...(items.data ?? []).map((x) => x.sortOrder)) + 10

  return (
    <div>
      <div className="mb-6 flex items-center justify-between">
        <div>
          <h1 className="text-2xl font-semibold">Expense items</h1>
          <p className="mt-1 text-sm text-slate-600">What a cost was for. The code is your own accounting code, if you keep one.</p>
        </div>
        <Button onClick={() => setEditing('new')}>New expense item</Button>
      </div>

      <ErrorMessage error={items.error} />
      {items.isPending && <p role="status" className="text-sm text-slate-500">Loading expense items…</p>}
      {items.data?.length === 0 && <p className="text-sm text-slate-600">No expense items yet.</p>}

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
                </TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      )}

      {editing !== null && (
        <ExpenseItemDialog
          key={editing === 'new' ? 'new' : editing.id}
          item={editing === 'new' ? undefined : editing}
          sortOrder={editing === 'new' ? nextOrder : editing.sortOrder}
          onClose={() => setEditing(null)}
        />
      )}

      {deleting && (
        <ConfirmDialog
          title={`Delete ${deleting.name}?`}
          description="An item that is used on a cost cannot be deleted. It can be made inactive, which takes it out of the choices for new costs."
          confirmLabel="Delete expense item"
          error={remove.error}
          busy={remove.isPending}
          onConfirm={() => remove.mutate(deleting.id, { onSuccess: () => setDeleting(null) })}
          onClose={() => setDeleting(null)}
        />
      )}
    </div>
  )
}

function ExpenseItemDialog({ item, sortOrder, onClose }: { item?: ExpenseItem; sortOrder: number; onClose: () => void }) {
  const [name, setName] = useState(item?.name ?? '')
  const [code, setCode] = useState(item?.code ?? '')
  const [isActive, setIsActive] = useState(item?.isActive ?? true)
  const [drillingClass, setDrillingClass] = useState(item?.drillingClass == null ? '' : String(item.drillingClass))
  const save = useSaveExpenseItem()

  function submit(event: FormEvent) {
    event.preventDefault()
    save.mutate(
      { id: item?.id, name: name.trim(), code: code.trim() || null, isActive, sortOrder, drillingClass: drillingClass === '' ? null : Number(drillingClass) },
      { onSuccess: onClose },
    )
  }

  return (
    <Dialog open onOpenChange={(open) => !open && onClose()}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{item ? `Edit ${item.name}` : 'New expense item'}</DialogTitle>
        </DialogHeader>
        <form onSubmit={submit} className="space-y-4">
          <div>
            <Label htmlFor="expense-item-name">Name</Label>
            <Input id="expense-item-name" required maxLength={80} value={name} onChange={(e) => setName(e.target.value)} />
            <FieldError error={save.error} field="name" />
          </div>
          <div>
            <Label htmlFor="expense-item-code">Code</Label>
            <Input id="expense-item-code" maxLength={20} value={code} onChange={(e) => setCode(e.target.value)} />
          </div>
          <div>
            <Label htmlFor="expense-item-class">Drilling class</Label>
            <Select id="expense-item-class" value={drillingClass} onChange={(e) => setDrillingClass(e.target.value)}>
              <option value="">None</option>
              {Object.entries(drillingClassLabels).map(([value, label]) => (
                <option key={value} value={value}>
                  {label}
                </option>
              ))}
            </Select>
            <p className="mt-1 text-xs text-slate-500">Groups a drilling job&apos;s costs. Leave it at None for items a drilling job does not use.</p>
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
