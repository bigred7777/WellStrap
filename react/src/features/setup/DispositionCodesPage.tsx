import { useState, type FormEvent } from 'react'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { ConfirmDialog } from '@/components/ui/confirm-dialog'
import { Dialog, DialogContent, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { ErrorMessage } from '@/components/ui/error-message'
import { FieldError, FormError } from '@/components/ui/field-error'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Select } from '@/components/ui/select'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { cn } from '@/lib/utils'
import {
  codeLabel,
  dispositionProducts,
  productLabels,
  useDeleteDispositionCode,
  useDispositionCodes,
  useSaveDispositionCode,
  type DispositionCode,
  type DispositionProduct,
} from './dispositionCodes'

const products: DispositionProduct[] = [dispositionProducts.oil, dispositionProducts.gas]

/** "oil code 1 Truck": a code said whole, since oil and gas may both have a code 1. */
const spoken = (code: DispositionCode) => `${productLabels[code.product].toLowerCase()} code ${codeLabel(code)}`

/** The tenant's disposition codes: where oil and gas went, as its regulator numbers it. */
export function DispositionCodesPage() {
  const codes = useDispositionCodes()
  const remove = useDeleteDispositionCode()
  const [editing, setEditing] = useState<DispositionCode | 'new' | null>(null)
  const [deleting, setDeleting] = useState<DispositionCode | null>(null)
  const all = codes.data ?? []

  return (
    <div>
      <div className="mb-6 flex items-center justify-between">
        <div>
          <h1 className="text-2xl font-semibold">Disposition codes</h1>
          <p className="mt-1 text-sm text-slate-600">
            Where oil and gas went, as your regulator numbers it. Meter types and run ticket dispositions are each given one of these, under Lists.
          </p>
        </div>
        <Button onClick={() => setEditing('new')}>New code</Button>
      </div>

      <ErrorMessage error={codes.error} />
      {codes.isPending && <p role="status" className="text-sm text-slate-500">Loading disposition codes…</p>}

      {codes.data && (
        <div className="grid items-start gap-6 xl:grid-cols-2">
          {products.map((product) => {
            const rows = all.filter((x) => x.product === product)
            const heading = `codes-${product}`
            return (
              <section key={product} className="rounded-xl border border-slate-200 bg-white p-5">
                <h2 id={heading} className="mb-2 text-lg font-semibold">
                  {productLabels[product]}
                </h2>
                {rows.length === 0 && <p className="text-sm text-slate-600">No {productLabels[product].toLowerCase()} codes yet.</p>}
                {rows.length > 0 && (
                  <Table aria-labelledby={heading}>
                    <TableHeader>
                      <TableRow>
                        <TableHead>Code</TableHead>
                        <TableHead>Name</TableHead>
                        <TableHead>State</TableHead>
                        <TableHead className="text-right">Actions</TableHead>
                      </TableRow>
                    </TableHeader>
                    <TableBody>
                      {rows.map((code) => (
                        <TableRow key={code.id} className={cn(!code.isActive && 'text-slate-400')}>
                          <TableCell className="tabular-nums">{code.code}</TableCell>
                          <TableCell className="font-medium">
                            {code.name}
                            {code.takesDirectEntry && (
                              <Badge variant="info" className="ml-2 whitespace-nowrap">
                                Direct entry
                              </Badge>
                            )}
                          </TableCell>
                          <TableCell>
                            <Badge variant={code.isActive ? 'success' : 'muted'}>{code.isActive ? 'Active' : 'Inactive'}</Badge>
                          </TableCell>
                          <TableCell className="space-x-2 whitespace-nowrap text-right">
                            <Button variant="outline" size="sm" onClick={() => setEditing(code)}>
                              Edit
                            </Button>
                            {!code.inUse && (
                              <Button
                                variant="outline"
                                size="sm"
                                aria-label={`Delete ${spoken(code)}`}
                                onClick={() => {
                                  remove.reset()
                                  setDeleting(code)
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
              </section>
            )
          })}
        </div>
      )}
      {codes.data && (
        <p className="mt-4 text-sm text-slate-600">
          One code for each product takes what is typed in by direct entry. A volume whose meter type or ticket disposition has no code is reported under
          &ldquo;No code&rdquo;.
        </p>
      )}

      {editing !== null && (
        <CodeDialog key={editing === 'new' ? 'new' : editing.id} item={editing === 'new' ? undefined : editing} all={all} onClose={() => setEditing(null)} />
      )}

      {deleting && (
        <ConfirmDialog
          title={`Delete ${spoken(deleting)}?`}
          description="The code is removed from the list. One that a meter type or a run ticket disposition has cannot be deleted; it can be made inactive, which takes it out of the pickers and still reports what carries it."
          confirmLabel="Delete code"
          error={remove.error}
          busy={remove.isPending}
          onConfirm={() => remove.mutate(deleting.id, { onSuccess: () => setDeleting(null) })}
          onClose={() => setDeleting(null)}
        />
      )}
    </div>
  )
}

function CodeDialog({ item, all, onClose }: { item?: DispositionCode; all: DispositionCode[]; onClose: () => void }) {
  const [product, setProduct] = useState<DispositionProduct>(item?.product ?? dispositionProducts.oil)
  const [code, setCode] = useState(item?.code ?? '')
  const [name, setName] = useState(item?.name ?? '')
  const [isActive, setIsActive] = useState(item?.isActive ?? true)
  const [takesDirectEntry, setTakesDirectEntry] = useState(item?.takesDirectEntry ?? false)
  const save = useSaveDispositionCode()

  const word = productLabels[product].toLowerCase()
  // A new code goes after the last of its product, wherever that one was put.
  const sortOrder = item?.sortOrder ?? Math.max(0, ...all.filter((x) => x.product === product).map((x) => x.sortOrder)) + 10
  const holder = all.find((x) => x.product === product && x.takesDirectEntry && x.id !== item?.id)

  function submit(event: FormEvent) {
    event.preventDefault()
    save.mutate(
      { id: item?.id, product, code: code.trim(), name: name.trim(), isActive, sortOrder, takesDirectEntry: takesDirectEntry && isActive },
      { onSuccess: onClose },
    )
  }

  return (
    <Dialog open onOpenChange={(open) => !open && onClose()}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{item ? `Edit ${spoken(item)}` : 'New code'}</DialogTitle>
        </DialogHeader>
        <form onSubmit={submit} className="space-y-4">
          {!item && (
            <div>
              <Label htmlFor="code-product">Product</Label>
              <Select id="code-product" value={product} onChange={(e) => setProduct(Number(e.target.value) as DispositionProduct)}>
                {products.map((x) => (
                  <option key={x} value={x}>
                    {productLabels[x]}
                  </option>
                ))}
              </Select>
              <p className="mt-1 text-xs text-slate-500">A code keeps its product, and is unique for it.</p>
            </div>
          )}
          <div>
            <Label htmlFor="code-code">Code</Label>
            <Input id="code-code" required maxLength={4} className="w-28" value={code} onChange={(e) => setCode(e.target.value)} />
            <FieldError error={save.error} field="code" />
          </div>
          <div>
            <Label htmlFor="code-name">Name</Label>
            <Input id="code-name" required maxLength={60} value={name} onChange={(e) => setName(e.target.value)} />
          </div>
          <div>
            <label className={cn('flex items-center gap-2 text-sm text-slate-700', !isActive && 'text-slate-400')}>
              <input
                type="checkbox"
                className="size-4 rounded border-slate-300"
                checked={takesDirectEntry && isActive}
                disabled={!isActive}
                onChange={(e) => setTakesDirectEntry(e.target.checked)}
              />
              Direct-entry {word} goes to this code
            </label>
            {takesDirectEntry && isActive && holder && (
              <p className="mt-1 text-xs text-slate-500">
                {holder.name} has it now. Choosing it here takes it from {holder.name}.
              </p>
            )}
          </div>
          <label className="flex items-center gap-2 text-sm text-slate-700">
            <input type="checkbox" className="size-4 rounded border-slate-300" checked={isActive} onChange={(e) => setIsActive(e.target.checked)} />
            Active
          </label>
          <FormError error={save.error} fields={['code']} />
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
